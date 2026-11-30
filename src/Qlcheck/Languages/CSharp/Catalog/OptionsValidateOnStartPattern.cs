// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// options-validate-on-start (plan 18): an `AddOptions<T>()` builder that is validated (`Validate`,
// `ValidateDataAnnotations`, or any other `Validate...` call on the OptionsBuilder<T>) but never gets
// `ValidateOnStart()`, so invalid configuration fails on first use instead of at startup. The builder's calls are the
// fluent chain, plus the calls on a local it is stored in. `AddOptionsWithValidateOnStart<T>()` is not reported.
// The Finding is on the chain; when the chain is one statement, the replacement appends `.ValidateOnStart()`.
// Test files are skipped (D2).
internal static class OptionsValidateOnStartPattern
{
    private const string AddOptionsMethod = "AddOptions";

    private const string ValidatePrefix = "Validate";

    private const string ValidateOnStartMethod = "ValidateOnStart";

    private const string ExtensionsType = "Microsoft.Extensions.DependencyInjection.OptionsServiceCollectionExtensions";

    private const string BuilderType = "Microsoft.Extensions.Options.OptionsBuilder`1";

    public static void Apply(WalkContext ctx, string id)
    {
        if (ctx.IsTestFile)
        {
            return;
        }

        foreach (var node in ctx.Nodes(SyntaxKind.InvocationExpression))
        {
            var root = (InvocationExpressionSyntax)node;
            if (!IsAddOptions(ctx, root))
            {
                continue;
            }

            var chain = ChainTop(ctx, root);
            var local = chain.Parent is EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax declarator }
                ? ctx.Model.GetDeclaredSymbol(declarator) as ILocalSymbol
                : null;
            var calls = ChainCalls(ctx, root).Concat(local is null ? [] : LocalCalls(ctx, local, chain)).ToList();
            if (!calls.Exists(IsValidation) || calls.Contains(ValidateOnStartMethod))
            {
                continue;
            }

            var replacement = local is null && chain.Parent is ExpressionStatementSyntax ? $"{chain}.{ValidateOnStartMethod}()" : null;
            ctx.ReportWith(id, chain, replacement);
        }
    }

    private static bool IsAddOptions(WalkContext ctx, InvocationExpressionSyntax invocation) =>
        Symbols.SymbolOf(ctx, invocation) is IMethodSymbol called
        && (called.ReducedFrom ?? called) is { Name: AddOptionsMethod } method
        && Symbols.QualifiedName(method.ContainingType) == ExtensionsType;

    private static bool IsValidation(string name) =>
        name.StartsWith(ValidatePrefix, StringComparison.Ordinal) && name != ValidateOnStartMethod;

    // The names of the methods called on the builder, in a fluent chain starting at `start`.
    private static IEnumerable<string> ChainCalls(WalkContext ctx, ExpressionSyntax start)
    {
        for (var current = start; Next(ctx, current) is { } next; current = next.Call)
        {
            yield return next.Name;
        }
    }

    // The whole fluent chain that starts at `start`.
    private static ExpressionSyntax ChainTop(WalkContext ctx, ExpressionSyntax start)
    {
        var current = start;
        while (Next(ctx, current) is { } next)
        {
            current = next.Call;
        }

        return current;
    }

    // `current.Name(...)` when `current` is an OptionsBuilder<T>.
    private static (InvocationExpressionSyntax Call, string Name)? Next(WalkContext ctx, ExpressionSyntax current) =>
        current.Parent is MemberAccessExpressionSyntax { Parent: InvocationExpressionSyntax call } member
        && member.Expression == current
        && call.Expression == member
        && Symbols.Is(Symbols.TypeOf(ctx, current), BuilderType)
            ? (call, member.Name.Identifier.ValueText)
            : null;

    // The calls made on the local the builder is stored in, anywhere in the same body.
    private static IEnumerable<string> LocalCalls(WalkContext ctx, ILocalSymbol local, SyntaxNode declaration)
    {
        var body = declaration.Ancestors().FirstOrDefault(ancestor => ancestor is BaseMethodDeclarationSyntax or AccessorDeclarationSyntax or LocalFunctionStatementSyntax or AnonymousFunctionExpressionSyntax) ?? declaration.SyntaxTree.GetRoot();
        return body.DescendantNodes()
            .OfType<IdentifierNameSyntax>()
            .Where(name => name.Identifier.ValueText == local.Name && SymbolEqualityComparer.Default.Equals(Symbols.SymbolOf(ctx, name), local))
            .SelectMany(name => ChainCalls(ctx, name));
    }
}
