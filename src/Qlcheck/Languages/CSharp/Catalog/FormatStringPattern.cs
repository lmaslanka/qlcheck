// Copyright (c) qlcheck contributors.
using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Operations;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// A composite format string, passed as a constant to a `format` parameter of string.Format, StringBuilder.AppendFormat,
// Console, TextWriter, Debug or Trace, that throws FormatException (unmatched braces, a placeholder past the last
// argument) or ignores an argument (plan 12). An argument array whose length is unknown is skipped.
internal static partial class FormatStringPattern
{
    private const string FormatParameter = "format";

    private const string IndexGroup = "index";

    private const string StrayGroup = "stray";

    private const int TimeoutMilliseconds = 200;

    private static readonly string[] FormattingTypes =
    [
        "System.String", "System.Text.StringBuilder", "System.Console", "System.IO.TextWriter",
        "System.Diagnostics.Debug", "System.Diagnostics.Trace",
    ];

    public static void Apply(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.InvocationExpression))
        {
            if (ctx.Model.GetOperation(node) is IInvocationOperation invocation
                && IsFormatting(invocation.TargetMethod)
                && invocation.Arguments.FirstOrDefault(IsFormat) is { Value.ConstantValue: { HasValue: true, Value: string format } } formatArgument
                && Problem(format, ArgumentCount(invocation, formatArgument.Parameter!.Ordinal)) is { } problem)
            {
                ctx.Report(id, formatArgument.Value.Syntax, problem);
            }
        }
    }

    private static bool IsFormatting(IMethodSymbol method) =>
        Array.Exists(FormattingTypes, type => Symbols.Is(method.ContainingType, type));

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

    // Null when the format is fine, or the argument count is unknown.
    private static string? Problem(string format, int? arguments)
    {
        if (arguments is not { } count)
        {
            return null;
        }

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

    // The placeholder indexes, read as .NET's composite formatting reads them; null when the string would throw.
    private static List<int>? Placeholders(string format)
    {
        var indexes = new List<int>();
        foreach (Match token in FormatToken().Matches(format))
        {
            if (token.Groups[StrayGroup].Success)
            {
                return null;
            }

            if (token.Groups[IndexGroup].Success)
            {
                indexes.Add(int.Parse(token.Groups[IndexGroup].ValueSpan, CultureInfo.InvariantCulture));
            }
        }

        return indexes;
    }

    // An escaped `{{` or `}}`, a format item `{index[,alignment][:format]}`, or a stray brace.
    [GeneratedRegex(@"\{\{|\}\}|\{(?<index>\d{1,6}) *(?:, *-?\d+ *)?(?::[^{}]*)?\}|(?<stray>[{}])", RegexOptions.None, TimeoutMilliseconds)]
    private static partial Regex FormatToken();
}
