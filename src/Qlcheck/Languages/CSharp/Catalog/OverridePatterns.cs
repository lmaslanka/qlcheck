// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Qlcheck.Languages.CSharp.Catalog;

// Rows about overrides and the method they override (plan 12).
internal static class OverridePatterns
{
    // Overrides the compiler asks for in pairs (CS0659, CS0661), where calling the base is how one of the pair is kept.
    private static readonly HashSet<string> PairedOverrides = new(StringComparer.Ordinal) { "Equals", "GetHashCode" };

    // Like Sonar's S1185: an override whose whole body passes its own parameters, in order, to the same base method.
    // Sealing overrides, overrides with attributes, and overrides that change a parameter default do something.
    public static void OverrideDoesMore(WalkContext ctx, string id)
    {
        foreach (var (method, symbol, overridden) in Overrides(ctx))
        {
            if (!method.Modifiers.Any(SyntaxKind.SealedKeyword)
                && method.AttributeLists.Count == 0
                && !PairedOverrides.Contains(symbol.Name)
                && !ChangesDefaults(symbol, overridden)
                && OnlyCall(method) is { } call
                && CallsBaseWithParameters(call, method))
            {
                ctx.Report(id, method.Identifier, "Remove the override.");
            }
        }
    }

    // Like Sonar's S1006: an override parameter whose default differs from the overridden method's. A call picks the
    // default of the type it is made through, so the same call gives different values.
    public static void OverrideKeepsDefaults(WalkContext ctx, string id)
    {
        foreach (var (method, symbol, overridden) in Overrides(ctx))
        {
            for (var index = 0; index < symbol.Parameters.Length && index < overridden.Parameters.Length; index++)
            {
                var parameter = symbol.Parameters[index];
                var original = overridden.Parameters[index];
                if (!SameDefault(parameter, original))
                {
                    var detail = original.HasExplicitDefaultValue
                        ? $"The overridden method's default is `{DefaultText(original)}`."
                        : "The overridden method has no default.";
                    ctx.Report(id, method.ParameterList.Parameters[index], detail);
                }
            }
        }
    }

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

    private static bool ChangesDefaults(IMethodSymbol method, IMethodSymbol overridden) =>
        method.Parameters.Zip(overridden.Parameters).Any(pair => !SameDefault(pair.First, pair.Second));

    private static bool SameDefault(IParameterSymbol left, IParameterSymbol right) =>
        left.HasExplicitDefaultValue == right.HasExplicitDefaultValue
        && (!left.HasExplicitDefaultValue || Equals(left.ExplicitDefaultValue, right.ExplicitDefaultValue));

    private static string DefaultText(IParameterSymbol parameter) =>
        parameter.ExplicitDefaultValue switch
        {
            null => "null",
            string text => $"\"{text}\"",
            bool flag => flag ? "true" : "false",
            var value => Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) ?? "null",
        };

    // The one call an override's body makes: `=> call`, `{ call; }` or `{ return call; }`.
    private static InvocationExpressionSyntax? OnlyCall(MethodDeclarationSyntax method) =>
        (method.ExpressionBody?.Expression ?? method.Body?.Statements switch
        {
            [ExpressionStatementSyntax statement] => statement.Expression,
            [ReturnStatementSyntax statement] => statement.Expression,
            _ => null,
        }) as InvocationExpressionSyntax;

    private static bool CallsBaseWithParameters(InvocationExpressionSyntax call, MethodDeclarationSyntax method) =>
        call.Expression is MemberAccessExpressionSyntax { Expression: BaseExpressionSyntax, Name: IdentifierNameSyntax name }
        && name.Identifier.Text == method.Identifier.Text
        && call.ArgumentList.Arguments.Count == method.ParameterList.Parameters.Count
        && call.ArgumentList.Arguments.Zip(method.ParameterList.Parameters).All(pair =>
            pair.First.NameColon is null
            && pair.First.Expression is IdentifierNameSyntax argument
            && argument.Identifier.Text == pair.Second.Identifier.Text);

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
