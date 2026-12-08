// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// prefer-char-overload (plan 24b): `StartsWith`, `EndsWith`, `IndexOf`, `Contains` or `Split` on `string` whose only
// argument is a constant string of one character (a literal or a named constant, D10), where every target has the
// `char` overload (D4): `IndexOf` and `Split` everywhere, the others .NET Core 2.1+/.NET Standard 2.1. Generated
// files are skipped. Finding on the argument; replacement the `char` literal when the argument is a literal.
internal static class CharOverloadPattern
{
    private static readonly HashSet<string> Everywhere = new(StringComparer.Ordinal) { "IndexOf", "Split" };

    private static readonly HashSet<string> SinceNetCore21 = new(StringComparer.Ordinal) { "StartsWith", "EndsWith", "Contains" };

    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        var recent = TargetFrameworks.Allow(ctx, TargetFrameworks.NetCore21);
        foreach (var node in ctx.Nodes(SyntaxKind.InvocationExpression))
        {
            if (node is InvocationExpressionSyntax { ArgumentList.Arguments: [{ Expression: var argument }] } invocation
                && HasCharOverload(ctx.Model, invocation, recent)
                && ctx.Model.GetConstantValue(argument) is { HasValue: true, Value: string { Length: 1 } text })
            {
                ctx.ReportWith(id, argument, argument.IsKind(SyntaxKind.StringLiteralExpression) ? SymbolDisplay.FormatLiteral(text[0], quote: true) : null);
            }
        }
    }

    // An instance method of `string` whose `char` overload every target has.
    private static bool HasCharOverload(SemanticModel model, InvocationExpressionSyntax invocation, bool recent)
    {
        if (model.GetSymbolInfo(invocation).Symbol is not IMethodSymbol { IsStatic: false, ContainingType.SpecialType: SpecialType.System_String } method)
        {
            return false;
        }

        return Everywhere.Contains(method.Name) || (recent && SinceNetCore21.Contains(method.Name));
    }
}
