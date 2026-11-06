// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Operations;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// A composite format string, passed as a constant to a `format` parameter of string.Format, StringBuilder.AppendFormat,
// Console, TextWriter, Debug or Trace, that throws FormatException (unmatched braces, a placeholder past the last
// argument) or ignores an argument (plan 12). An argument array whose length is unknown is skipped.
internal static class FormatStringPattern
{
    private const string FormatParameter = "format";

    private const int MaxIndex = 1_000_000;

    private static readonly string[] FormattingTypes =
    [
        "System.String", "System.Text.StringBuilder", "System.Console", "System.IO.TextWriter",
        "System.Diagnostics.Debug", "System.Diagnostics.Trace",
    ];

    public static void Apply(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.InvocationExpression))
        {
            if (ctx.Model.GetOperation(node) is not IInvocationOperation invocation
                || !FormattingTypes.Any(type => Symbols.Is(invocation.TargetMethod.ContainingType, type))
                || invocation.Arguments.FirstOrDefault(IsFormat) is not { Value.ConstantValue: { HasValue: true, Value: string format } } formatArgument
                || ArgumentCount(invocation, formatArgument.Parameter!.Ordinal) is not { } count
                || Problem(format, count) is not { } problem)
            {
                continue;
            }

            ctx.Report(id, formatArgument.Value.Syntax, problem);
        }
    }

    private static bool IsFormat(IArgumentOperation argument) =>
        argument.Parameter is { Name: FormatParameter, Type.SpecialType: SpecialType.System_String };

    // The arguments after the format; null when they are passed as an array of unknown length.
    private static int? ArgumentCount(IInvocationOperation invocation, int formatOrdinal)
    {
        var count = 0;
        foreach (var argument in invocation.Arguments.Where(argument => argument.Parameter!.Ordinal > formatOrdinal))
        {
            switch (argument.ArgumentKind)
            {
                case ArgumentKind.ParamArray when argument.Value is IArrayCreationOperation { Initializer: { } initializer }:
                    count += initializer.ElementValues.Length;
                    break;
                case ArgumentKind.ParamCollection when argument.Value is ICollectionExpressionOperation collection:
                    count += collection.Elements.Length;
                    break;
                case ArgumentKind.Explicit when !argument.Parameter!.IsParams:
                    count++;
                    break;
                default:
                    return null;
            }
        }

        return count;
    }

    private static string? Problem(string format, int count)
    {
        if (Placeholders(format) is not { } indexes)
        {
            return "Its braces do not match; write a literal `{` or `}` as `{{` or `}}`.";
        }

        if (indexes.Count > 0 && indexes.Max() >= count)
        {
            return $"`{{{indexes.Max()}}}` has no argument; there {(count == 1 ? "is 1" : $"are {count}")}.";
        }

        var unused = Enumerable.Range(0, count).FirstOrDefault(index => !indexes.Contains(index), -1);
        return unused >= 0 ? $"Argument {unused} is not used; add `{{{unused}}}` or remove it." : null;
    }

    // The placeholder indexes, parsed as .NET's composite formatting does; null when the string would throw.
    private static List<int>? Placeholders(string format)
    {
        var indexes = new List<int>();
        var at = 0;
        while (at < format.Length)
        {
            var c = format[at];
            if ((c == '{' || c == '}') && at + 1 < format.Length && format[at + 1] == c)
            {
                at += 2;
            }
            else if (c == '}')
            {
                return null;
            }
            else if (c == '{')
            {
                if (Item(format, ref at) is not { } index)
                {
                    return null;
                }

                indexes.Add(index);
            }
            else
            {
                at++;
            }
        }

        return indexes;
    }

    // `{index[,alignment][:format]}` starting at `at`, which ends just past it.
    private static int? Item(string format, ref int at)
    {
        at++;
        var index = 0;
        var start = at;
        while (at < format.Length && char.IsAsciiDigit(format[at]) && index < MaxIndex)
        {
            index = (index * 10) + (format[at] - '0');
            at++;
        }

        if (at == start)
        {
            return null;
        }

        Skip(format, ref at, ' ');
        if (at < format.Length && format[at] == ',')
        {
            at++;
            Skip(format, ref at, ' ');
            Skip(format, ref at, '-');
            var digits = at;
            while (at < format.Length && char.IsAsciiDigit(format[at]))
            {
                at++;
            }

            if (at == digits)
            {
                return null;
            }

            Skip(format, ref at, ' ');
        }

        if (at < format.Length && format[at] == ':')
        {
            while (at < format.Length && format[at] != '}')
            {
                if (format[at] == '{')
                {
                    return null;
                }

                at++;
            }
        }

        if (at >= format.Length || format[at] != '}')
        {
            return null;
        }

        at++;
        return index;
    }

    private static void Skip(string format, ref int at, char c)
    {
        while (at < format.Length && format[at] == c)
        {
            at++;
        }
    }
}
