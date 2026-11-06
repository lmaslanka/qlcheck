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

    private static List<ISimpleAssignmentOperation> DeadStores(ControlFlowGraph graph, HashSet<ILocalSymbol> excluded)
    {
        var blocks = graph.Blocks;
        var liveIn = blocks.Select(_ => new HashSet<ILocalSymbol>(SymbolEqualityComparer.Default)).ToArray();
        for (var changed = true; changed;)
        {
            changed = false;
            foreach (var block in blocks.Reverse())
            {
                var live = LiveOut(block, liveIn);
                Transfer(block, live, excluded, dead: null);
                if (!live.SetEquals(liveIn[block.Ordinal]))
                {
                    liveIn[block.Ordinal] = live;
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
        foreach (var operation in operations.Reverse())
        {
            var events = new List<(ILocalSymbol Local, ISimpleAssignmentOperation? Store)>();
            Events(operation, events);
            foreach (var (local, store) in Enumerable.Reverse(events))
            {
                Step(local, store, live, excluded, dead);
            }
        }
    }

    // A read makes its local live; a store kills it, and is dead when the local was not live.
    private static void Step(ILocalSymbol local, ISimpleAssignmentOperation? store, HashSet<ILocalSymbol> live, HashSet<ILocalSymbol> excluded, List<ISimpleAssignmentOperation>? dead)
    {
        if (store is null)
        {
            live.Add(local);
            return;
        }

        if (!live.Remove(local) && !excluded.Contains(local) && !IsTrivialInitializer(store))
        {
            dead?.Add(store);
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
