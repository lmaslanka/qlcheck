// Copyright (c) qlcheck contributors.
using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// The cookie flags a compilation's global cookie policy enforces (plan 37, D8): its source trees (generated ones
// excluded) call `UseCookiePolicy` and assign `Always` to the flag's `CookiePolicyOptions` property, by symbol, in an
// initializer or a statement outside any `if`, `?:`, `switch` or loop of the enclosing member (lambdas are seen
// through, so a policy configured only in Development does not count). Computed once per compilation.
internal static class CookiePolicy
{
    private const string OptionsType = "Microsoft.AspNetCore.Builder.CookiePolicyOptions";

    private const string ExtensionsType = "Microsoft.AspNetCore.Builder.CookiePolicyAppBuilderExtensions";

    private const string UseMethod = "UseCookiePolicy";

    private const string AlwaysField = "Always";

    private static readonly Dictionary<string, string> PolicyTypes = new(StringComparer.Ordinal)
    {
        ["HttpOnly"] = "Microsoft.AspNetCore.CookiePolicy.HttpOnlyPolicy",
        ["Secure"] = "Microsoft.AspNetCore.Http.CookieSecurePolicy",
    };

    private static readonly ConditionalWeakTable<Compilation, HashSet<string>> Cache = [];

    // Whether every cookie gets the flag (`HttpOnly` or `Secure`) from the policy.
    public static bool Enforces(Compilation compilation, string flag) => Cache.GetValue(compilation, Compute).Contains(flag);

    private static HashSet<string> Compute(Compilation compilation)
    {
        var flags = new HashSet<string>(StringComparer.Ordinal);
        var used = false;
        foreach (var tree in compilation.SyntaxTrees.Where(tree => !IsGenerated(tree)))
        {
            var model = new Lazy<SemanticModel>(() => compilation.GetSemanticModel(tree));
            var nodes = tree.GetRoot().DescendantNodes().ToList();
            used |= nodes.OfType<InvocationExpressionSyntax>().Any(invocation => IsUse(model, invocation));
            flags.UnionWith(nodes.OfType<AssignmentExpressionSyntax>().Select(assignment => EnforcedFlag(model, assignment)).OfType<string>());
        }

        return used ? flags : [];
    }

    private static bool IsGenerated(SyntaxTree tree) =>
        CSharpCompilations.IsGenerated(tree) || GeneratedFiles.IsGenerated(tree.FilePath, tree.GetText().ToString());

    private static bool IsUse(Lazy<SemanticModel> model, InvocationExpressionSyntax invocation) =>
        invocation.Expression is MemberAccessExpressionSyntax { Name.Identifier.ValueText: UseMethod }
        && model.Value.GetSymbolInfo(invocation).Symbol is IMethodSymbol method
        && Symbols.QualifiedName((method.ReducedFrom ?? method).ContainingType) == ExtensionsType;

    private static bool NamesAlways(ExpressionSyntax value) =>
        value is MemberAccessExpressionSyntax { Name.Identifier.ValueText: AlwaysField } or IdentifierNameSyntax { Identifier.ValueText: AlwaysField };

    // The flag an unconditional assignment sets to `Always` on the policy options.
    private static string? EnforcedFlag(Lazy<SemanticModel> model, AssignmentExpressionSyntax assignment) =>
        assignment.IsKind(SyntaxKind.SimpleAssignmentExpression)
        && NamesAlways(assignment.Right)
        && !IsConditional(assignment)
        && model.Value.GetSymbolInfo(assignment.Left).Symbol is IPropertySymbol { ContainingType: var owner } property
        && Symbols.QualifiedName(owner) == OptionsType
        && PolicyTypes.TryGetValue(property.Name, out var policyType)
        && model.Value.GetSymbolInfo(assignment.Right).Symbol is IFieldSymbol { Name: AlwaysField, ContainingType: var policy }
        && Symbols.QualifiedName(policy) == policyType
            ? property.Name
            : null;

    // Inside a branch or loop of the enclosing member, looking through lambdas.
    private static bool IsConditional(SyntaxNode node) =>
        node.Ancestors()
            .TakeWhile(ancestor => ancestor is not (BaseMethodDeclarationSyntax or AccessorDeclarationSyntax or LocalFunctionStatementSyntax))
            .Any(ancestor => ancestor is IfStatementSyntax or ConditionalExpressionSyntax or SwitchStatementSyntax or SwitchExpressionSyntax or CommonForEachStatementSyntax or ForStatementSyntax or WhileStatementSyntax or DoStatementSyntax);
}
