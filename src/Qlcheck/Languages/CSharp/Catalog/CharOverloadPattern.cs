// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// prefer-char-overload (plan 24b): `StartsWith`, `EndsWith`, `IndexOf`, `Contains` or `Split` on `string` whose only
// argument is a constant string of one character (a literal or a named constant, D10), where every target has a
// `char` overload callable with that one argument (D4; plan 40 asks the index of framework APIs per overload:
// `IndexOf` and `Split` everywhere, `StartsWith` and `EndsWith` .NET Core 2.0, `Contains` .NET Core 2.1, all three
// .NET Standard 2.1 and no .NET Framework). Generated files are skipped. Finding on the argument; replacement the
// `char` literal when the argument is a literal.
internal static class CharOverloadPattern
{
    private static readonly HashSet<string> Names = new(StringComparer.Ordinal) { "StartsWith", "EndsWith", "IndexOf", "Contains", "Split" };

    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var node in ctx.Nodes(SyntaxKind.InvocationExpression))
        {
            if (node is InvocationExpressionSyntax { ArgumentList.Arguments: [{ Expression: var argument }] } invocation
                && HasCharOverload(ctx, invocation)
                && ctx.Model.GetConstantValue(argument) is { HasValue: true, Value: string { Length: 1 } text })
            {
                ctx.ReportWith(id, argument, argument.IsKind(SyntaxKind.StringLiteralExpression) ? SymbolDisplay.FormatLiteral(text[0], quote: true) : null);
            }
        }
    }

    // An instance method of `string` with a `char` overload every target has.
    private static bool HasCharOverload(WalkContext ctx, InvocationExpressionSyntax invocation) =>
        ctx.Model.GetSymbolInfo(invocation).Symbol is IMethodSymbol { IsStatic: false, ContainingType.SpecialType: SpecialType.System_String } method
        && Names.Contains(method.Name)
        && method.ContainingType.GetMembers(method.Name)
            .OfType<IMethodSymbol>()
            .Any(overload => !overload.IsStatic && TakesOneChar(overload) && TargetFrameworks.Allow(ctx, overload));

    // `(char)` or `(params char[])`, any further parameters optional.
    private static bool TakesOneChar(IMethodSymbol overload) =>
        overload.Parameters is [var first, .. var rest]
        && (first.Type.SpecialType == SpecialType.System_Char || first is { IsParams: true, Type: IArrayTypeSymbol { ElementType.SpecialType: SpecialType.System_Char } })
        && rest.All(parameter => parameter.IsOptional);
}
