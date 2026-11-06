// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.FlowAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Qlcheck.Languages.CSharp.Catalog;

// A value stored in a local that no path reads before it is overwritten or the body ends (plan 12), found by a
// backwards liveness pass over each body's control-flow graph. Like Sonar's S1854, an initializer to a trivial
// default (`null`, `0`, `""`...) is not reported, nor are `foreach` variables and locals never named again
// (unused-local's). Anything unclear is left alone: locals captured by a lambda, local function or query, ref and `using`
// locals, locals a catch, filter or finally touches (the graph has no edge from every statement into them), and
// compound assignments, increments and `ref`/`out` arguments, which count as reads.
internal static class UnusedAssignmentPattern
{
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

    private static List<ISimpleAssignmentOperation> DeadStores(ControlFlowGraph graph, HashSet<ILocalSymbol> excluded)
    {
        var blocks = graph.Blocks;
        var liveIn = blocks.Select(_ => new HashSet<ILocalSymbol>(SymbolEqualityComparer.Default)).ToArray();
        for (var changed = true; changed;)
        {
            changed = false;
            for (var index = blocks.Length - 1; index >= 0; index--)
            {
                var live = LiveOut(blocks[index], liveIn);
                Transfer(blocks[index], live, excluded, dead: null);
                if (!live.SetEquals(liveIn[index]))
                {
                    liveIn[index] = live;
                    changed = true;
                }
            }
        }

        var dead = new List<ISimpleAssignmentOperation>();
        foreach (var block in blocks)
        {
            Transfer(block, LiveOut(block, liveIn), excluded, dead);
        }

        return dead;
    }

    private static HashSet<ILocalSymbol> LiveOut(BasicBlock block, HashSet<ILocalSymbol>[] liveIn)
    {
        var live = new HashSet<ILocalSymbol>(SymbolEqualityComparer.Default);
        foreach (var successor in new[] { block.FallThroughSuccessor, block.ConditionalSuccessor })
        {
            if (successor?.Destination is { } destination)
            {
                live.UnionWith(liveIn[destination.Ordinal]);
            }
        }

        return live;
    }

    // Walks the block backwards from its live-out set, leaving its live-in set; collects dead stores when asked.
    private static void Transfer(BasicBlock block, HashSet<ILocalSymbol> live, HashSet<ILocalSymbol> excluded, List<ISimpleAssignmentOperation>? dead)
    {
        var operations = block.BranchValue is null ? block.Operations : block.Operations.Add(block.BranchValue);
        for (var index = operations.Length - 1; index >= 0; index--)
        {
            var events = new List<(ILocalSymbol Local, ISimpleAssignmentOperation? Store)>();
            Events(operations[index], events);
            for (var at = events.Count - 1; at >= 0; at--)
            {
                var (local, store) = events[at];
                if (store is null)
                {
                    live.Add(local);
                }
                else if (live.Remove(local) || excluded.Contains(local))
                {
                    continue;
                }
                else if (!IsTrivialInitializer(store))
                {
                    dead?.Add(store);
                }
            }
        }
    }

    // Reads (no store) and simple stores of locals, in evaluation order: an assignment's value before its store.
    private static void Events(IOperation operation, List<(ILocalSymbol, ISimpleAssignmentOperation?)> events)
    {
        switch (operation)
        {
            case ISimpleAssignmentOperation { Target: ILocalReferenceOperation target, IsRef: false } assignment:
                Events(assignment.Value, events);
                events.Add((target.Local, assignment));
                break;
            case ILocalReferenceOperation reference:
                events.Add((reference.Local, null));
                break;
            default:
                foreach (var child in operation.ChildOperations)
                {
                    Events(child, events);
                }

                break;
        }
    }

    // `var x = null;`, `0`, `-1`, `1`, `true`, `false`, `""`, `string.Empty` or `default` when declared.
    private static bool IsTrivialInitializer(ISimpleAssignmentOperation store) =>
        store.Target is ILocalReferenceOperation { IsDeclaration: true }
        && store.Value.Syntax is var value
        && (value is LiteralExpressionSyntax { Token.ValueText: "" or "0" or "1" or "true" or "false" } or LiteralExpressionSyntax { RawKind: (int)SyntaxKind.NullLiteralExpression or (int)SyntaxKind.DefaultLiteralExpression }
            || value is PrefixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.UnaryMinusExpression, Operand: LiteralExpressionSyntax { Token.ValueText: "1" } }
            || value is MemberAccessExpressionSyntax { Expression: PredefinedTypeSyntax, Name.Identifier.Text: "Empty" }
            || value is DefaultExpressionSyntax);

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
                if (local.IsRef || local.IsUsing || local.IsConst || IsOpaque(name))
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
