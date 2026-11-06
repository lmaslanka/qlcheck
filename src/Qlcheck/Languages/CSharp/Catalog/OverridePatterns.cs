// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Qlcheck.Languages.CSharp.Catalog;

// Rows about overrides and the method they override (plan 12).
internal static class OverridePatterns
{
    // Like Sonar's S3262 and S3600: an override whose parameter takes `params` where the overridden one does not, or
    // the reverse, so callers through the base and the derived type must call it differently.
    public static void ParamsOnOverride(WalkContext ctx, string id)
    {
        foreach (var (method, _, overridden) in Overrides(ctx))
        {
            var parameters = method.ParameterList.Parameters;
            for (var index = 0; index < parameters.Count && index < overridden.Parameters.Length; index++)
            {
                var hasParams = parameters[index].Modifiers.Any(SyntaxKind.ParamsKeyword);
                var baseParams = DeclaresParams(overridden.Parameters[index]);
                if (hasParams != baseParams)
                {
                    var detail = baseParams
                        ? "Add `params`, as the overridden method has."
                        : "Remove `params`; the overridden method has none.";
                    ctx.Report(id, parameters[index], detail);
                }
            }
        }
    }

    // Roslyn gives an override's parameters the `params` of the method they override, so read the declaration when
    // there is one.
    private static bool DeclaresParams(IParameterSymbol parameter) =>
        parameter.DeclaringSyntaxReferences is [var reference, ..] && reference.GetSyntax() is ParameterSyntax syntax
            ? syntax.Modifiers.Any(SyntaxKind.ParamsKeyword)
            : parameter.IsParams;

    private static IEnumerable<(MethodDeclarationSyntax Method, IMethodSymbol Symbol, IMethodSymbol Overridden)> Overrides(WalkContext ctx)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.MethodDeclaration))
        {
            var method = (MethodDeclarationSyntax)node;
            if (method.Modifiers.Any(SyntaxKind.OverrideKeyword)
                && ctx.Model.GetDeclaredSymbol(method) is { OverriddenMethod: { } overridden } symbol)
            {
                yield return (method, symbol, overridden);
            }
        }
    }
}
