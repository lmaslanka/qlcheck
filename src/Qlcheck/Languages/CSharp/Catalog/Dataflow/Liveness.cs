// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.FlowAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Qlcheck.Languages.CSharp.Catalog.Dataflow;

// A backwards liveness pass over a control-flow graph (plan 12, moved here and widened to parameters by plan 28). A
// local or parameter reference is a read; a simple non-ref assignment to one is a store, whose value is evaluated
// first. Everything else, compound assignments, increments and `ref`/`out` arguments included, is walked for reads.
// Lambdas and local functions are sub-graphs and are not walked: a capture is only an
// `IFlowAnonymousFunctionOperation`, so callers exclude captured symbols themselves.
// The graph has no edge from a `try` block into its `catch` handlers, so (plan 39, D3) what a handler of an enclosing
// `try`/`catch` reads is live at every point of a block inside the `try`: any operation there may throw into it, so a
// store there neither kills it nor is dead because of it. `finally` stays opaque (`IsOpaque`).
internal static class Liveness
{
    public static LivenessResult Analyze(ControlFlowGraph graph)
    {
        var blocks = graph.Blocks;
        var liveIn = blocks.Select(_ => new HashSet<ISymbol>(SymbolEqualityComparer.Default)).ToArray();
        for (var changed = true; changed;)
        {
            changed = false;
            foreach (var block in blocks.Reverse())
            {
                var handlers = Handlers(block, liveIn);
                var live = LiveOut(block, liveIn);
                live.UnionWith(handlers);
                Transfer(block, live, handlers, dead: null);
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
            var handlers = Handlers(block, liveIn);
            var live = LiveOut(block, liveIn);
            live.UnionWith(handlers);
            Transfer(block, live, handlers, dead);
        }

        return new LivenessResult(dead, liveIn);
    }

    // A name inside a lambda, local function, query, catch, filter or `finally`: the graph has no edge from every
    // statement into those, so callers leave the symbols named there alone.
    public static bool IsOpaque(SyntaxNode name) =>
        name.Ancestors().Any(ancestor => ancestor is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax or QueryExpressionSyntax
            or CatchClauseSyntax or CatchFilterClauseSyntax or FinallyClauseSyntax);

    private static HashSet<ISymbol> LiveOut(BasicBlock block, HashSet<ISymbol>[] liveIn)
    {
        var live = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        foreach (var successor in new[] { block.FallThroughSuccessor, block.ConditionalSuccessor })
        {
            if (successor?.Destination is { } destination)
            {
                live.UnionWith(liveIn[destination.Ordinal]);
            }
        }

        return live;
    }

    // What the `catch` and filter handlers of every `try` region enclosing the block read on entry.
    private static HashSet<ISymbol> Handlers(BasicBlock block, HashSet<ISymbol>[] liveIn)
    {
        var handlers = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        for (var region = block.EnclosingRegion; region is not null; region = region.EnclosingRegion)
        {
            if (region is { Kind: ControlFlowRegionKind.Try, EnclosingRegion: { Kind: ControlFlowRegionKind.TryAndCatch } tryAndCatch })
            {
                foreach (var handler in tryAndCatch.NestedRegions.Where(nested => nested.Kind is ControlFlowRegionKind.Catch or ControlFlowRegionKind.FilterAndHandler))
                {
                    handlers.UnionWith(liveIn[handler.FirstBlockOrdinal]);
                }
            }
        }

        return handlers;
    }

    // Walks the block backwards from its live-out set, leaving its live-in set; collects dead stores when asked. A
    // symbol a handler reads stays live across a store.
    private static void Transfer(BasicBlock block, HashSet<ISymbol> live, HashSet<ISymbol> handlers, List<ISimpleAssignmentOperation>? dead)
    {
        var operations = block.BranchValue is null ? block.Operations : block.Operations.Add(block.BranchValue);
        foreach (var operation in operations.Reverse())
        {
            var events = new List<(ISymbol Symbol, ISimpleAssignmentOperation? Store)>();
            Events(operation, events);
            foreach (var (symbol, store) in Enumerable.Reverse(events))
            {
                // A read makes its symbol live; a store kills it, and is dead when the symbol was not live.
                if (store is null)
                {
                    live.Add(symbol);
                    continue;
                }

                if (!live.Remove(symbol))
                {
                    dead?.Add(store);
                }

                if (handlers.Contains(symbol))
                {
                    live.Add(symbol);
                }
            }
        }
    }

    // Reads (no store) and simple stores of locals and parameters, in evaluation order: an assignment's value before
    // its store.
    private static void Events(IOperation operation, List<(ISymbol, ISimpleAssignmentOperation?)> events)
    {
        if (operation is ISimpleAssignmentOperation { IsRef: false } assignment && Tracked(assignment.Target) is { } target)
        {
            Events(assignment.Value, events);
            events.Add((target, assignment));
            return;
        }

        if (Tracked(operation) is { } read)
        {
            events.Add((read, null));
            return;
        }

        foreach (var child in operation.ChildOperations)
        {
            Events(child, events);
        }
    }

    private static ISymbol? Tracked(IOperation operation) =>
        operation switch
        {
            ILocalReferenceOperation local => local.Local,
            IParameterReferenceOperation parameter => parameter.Parameter,
            _ => null,
        };
}
