// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// prefer-string-create (plan 24b): an interpolated string literal formatted through `FormattableString`:
// `FormattableString.Invariant($"...")`, `FormattableString.CurrentCulture($"...")` or
// `((FormattableString)$"...").ToString(provider)`, on .NET 6+ (D4). The detail gives the `string.Create` call, or
// the interpolated string itself for the current culture. No replacement: `System.Globalization` may not be imported.
// Generated files are skipped. Finding on the call.
internal static class StringCreatePattern
{
    private const string FormattableType = "System.FormattableString";

    private const string InvariantMethod = "Invariant";

    private const string CurrentCultureMethod = "CurrentCulture";

    private const string ToStringMethod = "ToString";

    private const string Itself = "Use the interpolated string itself.";

    private const string InvariantCulture = "CultureInfo.InvariantCulture";

    // `string.Create(IFormatProvider, ref DefaultInterpolatedStringHandler)`: .NET 6 (plan 40).
    private const string StringCreateApi = "M:System.String.Create(System.IFormatProvider,System.Runtime.CompilerServices.DefaultInterpolatedStringHandler@)~System.String";

    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text) || !TargetFrameworks.Allow(ctx, StringCreateApi))
        {
            return;
        }

        foreach (var node in ctx.Nodes(SyntaxKind.InvocationExpression))
        {
            if (node is InvocationExpressionSyntax invocation
                && ctx.Model.GetSymbolInfo(invocation).Symbol is IMethodSymbol { ContainingType: { } type } method
                && Symbols.QualifiedName(type) == FormattableType
                && Detail(invocation, method) is { } detail)
            {
                ctx.Report(id, invocation, detail);
            }
        }
    }

    private static string? Detail(InvocationExpressionSyntax invocation, IMethodSymbol method) =>
        (method.Name, invocation) switch
        {
            (InvariantMethod, { ArgumentList.Arguments: [{ Expression: InterpolatedStringExpressionSyntax text }] }) => Create(InvariantCulture, text),
            (CurrentCultureMethod, { ArgumentList.Arguments: [{ Expression: InterpolatedStringExpressionSyntax }] }) => Itself,
            (ToStringMethod, { Expression: MemberAccessExpressionSyntax { Expression: var receiver }, ArgumentList.Arguments: [var provider] })
                when Shapes.Unwrapped(receiver) is CastExpressionSyntax { Expression: var cast } && Shapes.Unwrapped(cast) is InterpolatedStringExpressionSyntax text
                => Create(provider.Expression.ToString(), text),
            _ => null,
        };

    private static string Create(string provider, InterpolatedStringExpressionSyntax text) =>
        $"Use `string.Create({provider}, {text})`.";
}
