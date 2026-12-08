// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.FlowAnalysis;
using Microsoft.CodeAnalysis.Operations;
using Qlcheck.Languages.CSharp.Catalog.Dataflow;

namespace Qlcheck.Languages.CSharp.Catalog;

// A value stored in a local that no path reads before it is overwritten or the body ends (plan 12), found by a
// backwards liveness pass over each body's control-flow graph. Like Sonar's S1854, an initializer to a trivial
// default (`null`, `0`, `""`...) is not reported, nor are `foreach` variables and locals never named again
// (unused-local's). Anything unclear is left alone: locals captured by a lambda, local function or query, ref and `using`
// locals, locals a catch, filter or finally touches (the graph has no edge from every statement into them), and
// compound assignments, increments and `ref`/`out` arguments, which count as reads.
internal static class UnusedAssignmentPattern
{
    private static readonly HashSet<string> TrivialValues = new(StringComparer.Ordinal)
    {
        "null", "default", "0", "1", "-1", "true", "false", "\"\"", "string.Empty", "String.Empty",
    };

    public static void Apply(WalkContext ctx, string id)
    {
        var relevant = ctx.Dataflow.Graphs.Where((_, tokens) => tokens.Any(token => token.IsKind(SyntaxKind.EqualsToken)));
        foreach (var body in relevant)
        {
            var excluded = Excluded(ctx, body.Declaration);
            foreach (var store in DeadStores(body.Graph, excluded))
            {
                ctx.Report(id, store.Syntax, "Nothing reads this value; remove the assignment.");
            }
        }
    }

    // The liveness pass's dead stores to locals (never parameters, plan 28 D12), less excluded locals and trivial
    // initializers.
    private static IEnumerable<ISimpleAssignmentOperation> DeadStores(ControlFlowGraph graph, HashSet<ILocalSymbol> excluded) =>
        Liveness.Analyze(graph).DeadStores
            .Where(store => store.Target is ILocalReferenceOperation { Local: var local } && !excluded.Contains(local) && !IsTrivialInitializer(store));

    // A declaration's `= null`, `default`, `0`, `1`, `-1`, `true`, `false`, `""` or `string.Empty`.
    private static bool IsTrivialInitializer(ISimpleAssignmentOperation store) =>
        store.Target is ILocalReferenceOperation { IsDeclaration: true }
        && (store.Value.Syntax is DefaultExpressionSyntax || TrivialValues.Contains(store.Value.Syntax.ToString()));

    // Locals whose liveness the graph cannot show, `foreach` variables, and locals never named after their
    // declaration, which are unused-local's.
    private static HashSet<ILocalSymbol> Excluded(WalkContext ctx, SyntaxNode declaration)
    {
        var excluded = new HashSet<ILocalSymbol>(SymbolEqualityComparer.Default);
        var named = new HashSet<ILocalSymbol>(SymbolEqualityComparer.Default);
        foreach (var name in declaration.DescendantNodes().OfType<IdentifierNameSyntax>())
        {
            if (ctx.Model.GetSymbolInfo(name).Symbol is ILocalSymbol local)
            {
                named.Add(local);
                if (local is { IsRef: true } or { IsUsing: true } or { IsConst: true } || IsOpaque(name))
                {
                    excluded.Add(local);
                }
            }
        }

        foreach (var node in declaration.DescendantNodes().Where(node => node is VariableDeclaratorSyntax or ForEachStatementSyntax))
        {
            if (ctx.Model.GetDeclaredSymbol(node) is ILocalSymbol local && (node is ForEachStatementSyntax || !named.Contains(local)))
            {
                excluded.Add(local);
            }
        }

        return excluded;
    }

    private static bool IsOpaque(SyntaxNode name) =>
        name.Ancestors().Any(ancestor => ancestor is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax or QueryExpressionSyntax
            or CatchClauseSyntax or CatchFilterClauseSyntax or FinallyClauseSyntax);
}
