// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Qlcheck.Languages.CSharp.Catalog;

// Rows about overrides and hiding, and the base member involved (plan 12).
internal static class OverridePatterns
{
    private const string NullText = "null";

    // Overrides the compiler asks for in pairs (CS0659, CS0661), where calling the base is how one of the pair is kept.
    private static readonly HashSet<string> PairedOverrides = new(StringComparer.Ordinal) { "Equals", "GetHashCode" };

    // Like Sonar's S1185: an override whose whole body passes its own parameters, in order, to the same base method.
    // Sealing overrides, overrides with attributes, and overrides that change a parameter default do something.
    public static void OverrideDoesMore(WalkContext ctx, string id)
    {
        foreach (var (method, symbol, overridden) in Overrides(ctx))
        {
            if (AddsNothing(method, symbol, overridden)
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

    // Like Sonar's S4015: a method or property that hides a base member with narrower visibility. Callers through the
    // derived type at the narrower level get the new member; everyone else still gets the base one.
    public static void NoNarrowVisibility(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Tree.GetRoot().DescendantNodes().Where(node => node is MethodDeclarationSyntax or PropertyDeclarationSyntax))
        {
            if (ctx.Model.GetDeclaredSymbol(node) is { IsOverride: false } symbol
                && !IsExplicitImplementation(symbol)
                && Hidden(symbol) is { } hidden
                && Narrower(symbol.DeclaredAccessibility, hidden.DeclaredAccessibility))
            {
                var name = node is MethodDeclarationSyntax method ? method.Identifier : ((PropertyDeclarationSyntax)node).Identifier;
                var access = SyntaxFacts.GetText(hidden.DeclaredAccessibility);
                ctx.Report(id, name, $"It hides the {access} `{hidden.ContainingType.Name}.{hidden.Name}`, which callers through the base type still reach.");
            }
        }
    }

    private static bool IsExplicitImplementation(ISymbol symbol) =>
        symbol is IMethodSymbol { ExplicitInterfaceImplementations.IsEmpty: false } or IPropertySymbol { ExplicitInterfaceImplementations.IsEmpty: false };

    // The nearest base member, visible to the derived type, with the same name and parameters.
    private static ISymbol? Hidden(ISymbol member)
    {
        for (var type = member.ContainingType.BaseType; type is not null; type = type.BaseType)
        {
            var match = type.GetMembers(member.Name).FirstOrDefault(other =>
                other.DeclaredAccessibility != Accessibility.Private && other.Kind == member.Kind && SameParameters(member, other));
            if (match is not null)
            {
                return match;
            }
        }

        return null;
    }

    private static bool SameParameters(ISymbol left, ISymbol right) =>
        (left, right) switch
        {
            (IMethodSymbol a, IMethodSymbol b) => a.TypeParameters.Length == b.TypeParameters.Length
                && a.Parameters.Length == b.Parameters.Length
                && a.Parameters.Zip(b.Parameters).All(pair => pair.First.RefKind == pair.Second.RefKind
                    && SymbolEqualityComparer.Default.Equals(pair.First.Type, pair.Second.Type)),
            (IPropertySymbol a, IPropertySymbol b) => a.Parameters.Length == b.Parameters.Length,
            _ => false,
        };

    // Protected and internal reach different callers, so neither is narrower than the other.
    private static bool Narrower(Accessibility member, Accessibility hidden) =>
        hidden switch
        {
            Accessibility.Public => member != Accessibility.Public,
            Accessibility.ProtectedOrInternal => member is not (Accessibility.Public or Accessibility.ProtectedOrInternal),
            Accessibility.Protected or Accessibility.Internal => member is Accessibility.Private or Accessibility.ProtectedAndInternal,
            _ => member == Accessibility.Private,
        };

    private static bool AddsNothing(MethodDeclarationSyntax method, IMethodSymbol symbol, IMethodSymbol overridden) =>
        method is { AttributeLists.Count: 0 }
        && !method.Modifiers.Any(SyntaxKind.SealedKeyword)
        && !PairedOverrides.Contains(symbol.Name)
        && !ChangesDefaults(symbol, overridden);

    private static bool ChangesDefaults(IMethodSymbol method, IMethodSymbol overridden) =>
        method.Parameters.Zip(overridden.Parameters).Any(pair => !SameDefault(pair.First, pair.Second));

    private static bool SameDefault(IParameterSymbol left, IParameterSymbol right) =>
        left.HasExplicitDefaultValue == right.HasExplicitDefaultValue
        && (!left.HasExplicitDefaultValue || Equals(left.ExplicitDefaultValue, right.ExplicitDefaultValue));

    private static string DefaultText(IParameterSymbol parameter) =>
        parameter.ExplicitDefaultValue switch
        {
            null => NullText,
            string text => $"\"{text}\"",
            bool flag => flag ? "true" : "false",
            var value => Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) ?? NullText,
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
