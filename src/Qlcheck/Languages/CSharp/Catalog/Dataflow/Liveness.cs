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
// On request (plan 39), fields of `this` the `fields` predicate accepts are tracked too: `_f` and `this._f`, never
// `other._f` or an object-initializer entry. With a `barrier` predicate, the result's `CrossBarrier` holds each
// tracked symbol live right after an operation it accepts; an operation's children are walked before it, so a call's
// arguments are read before the call.
internal static class Liveness
{
    public static LivenessResult Analyze(ControlFlowGraph graph, Func<IFieldSymbol, bool>? fields = null, Func<IOperation, bool>? barrier = null)
    {
        var tracking = new Tracking(fields, barrier, Captures(graph, fields));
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
                Transfer(block, live, handlers, tracking, results: null);
                if (!live.SetEquals(liveIn[block.Ordinal]))
                {
                    liveIn[block.Ordinal] = live;
                    changed = true;
                }
            }
        }

        var results = (Dead: new List<ISimpleAssignmentOperation>(), CrossBarrier: new HashSet<ISymbol>(SymbolEqualityComparer.Default));
        foreach (var block in blocks)
        {
            var handlers = Handlers(block, liveIn);
            var live = LiveOut(block, liveIn);
            live.UnionWith(handlers);
            Transfer(block, live, handlers, tracking, results);
        }

        return new LivenessResult(results.Dead, liveIn, results.CrossBarrier);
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

    // Walks the block backwards from its live-out set, leaving its live-in set; collects dead stores and the symbols
    // live after a barrier when asked. A symbol a handler reads stays live across a store.
    private static void Transfer(
        BasicBlock block,
        HashSet<ISymbol> live,
        HashSet<ISymbol> handlers,
        Tracking tracking,
        (List<ISimpleAssignmentOperation> Dead, HashSet<ISymbol> CrossBarrier)? results)
    {
        var operations = block.BranchValue is null ? block.Operations : block.Operations.Add(block.BranchValue);
        foreach (var operation in operations.Reverse())
        {
            var events = new List<Event>();
            Events(operation, tracking, events);
            foreach (var (symbol, store) in Enumerable.Reverse(events))
            {
                // A barrier records what is live after it; a read makes its symbol live; a store kills it, and is dead
                // when the symbol was not live.
                if (symbol is null)
                {
                    results?.CrossBarrier.UnionWith(live);
                    continue;
                }

                if (store is null)
                {
                    live.Add(symbol);
                    continue;
                }

                if (!live.Remove(symbol))
                {
                    results?.Dead.Add(store);
                }

                if (handlers.Contains(symbol))
                {
                    live.Add(symbol);
                }
            }
        }
    }

    // A field of `this` the graph captures before a conditional value (`_f = b ? 1 : 2`): its capture holds the location,
    // and each reference to the capture is the read or, as an assignment's target, the store.
    private static Dictionary<CaptureId, ISymbol> Captures(ControlFlowGraph graph, Func<IFieldSymbol, bool>? fields)
    {
        var captures = new Dictionary<CaptureId, ISymbol>();
        if (fields is null)
        {
            return captures;
        }

        var tracking = new Tracking(fields, Barrier: null, captures);
        foreach (var capture in graph.Blocks.SelectMany(block => block.Operations).SelectMany(operation => operation.DescendantsAndSelf()).OfType<IFlowCaptureOperation>())
        {
            if (capture.Value is IFieldReferenceOperation && Tracked(capture.Value, tracking) is { } field)
            {
                captures[capture.Id] = field;
            }
        }

        return captures;
    }

    // Reads (no store), simple stores and barriers (no symbol), in evaluation order: an assignment's value before its
    // store, an operation's children before the operation.
    private static void Events(IOperation operation, Tracking tracking, List<Event> events)
    {
        if (operation is ISimpleAssignmentOperation { IsRef: false } assignment && Tracked(assignment.Target, tracking) is { } target)
        {
            Events(assignment.Value, tracking, events);
            events.Add(new Event(target, assignment));
            return;
        }

        if (Tracked(operation, tracking) is { } read)
        {
            events.Add(new Event(read, null));
            return;
        }

        if (operation is IFlowCaptureOperation capture && tracking.Captures.ContainsKey(capture.Id))
        {
            return;
        }

        foreach (var child in operation.ChildOperations)
        {
            Events(child, tracking, events);
        }

        if (tracking.Barrier?.Invoke(operation) == true)
        {
            events.Add(new Event(null, null));
        }
    }

    private static ISymbol? Tracked(IOperation operation, Tracking tracking) =>
        operation switch
        {
            ILocalReferenceOperation local => local.Local,
            IParameterReferenceOperation parameter => parameter.Parameter,
            IFieldReferenceOperation { Instance: IInstanceReferenceOperation { ReferenceKind: InstanceReferenceKind.ContainingTypeInstance } } field
                when tracking.Fields?.Invoke(field.Field.OriginalDefinition) == true => field.Field.OriginalDefinition,
            IFlowCaptureReferenceOperation reference => tracking.Captures.GetValueOrDefault(reference.Id),
            _ => null,
        };

    private sealed record Tracking(Func<IFieldSymbol, bool>? Fields, Func<IOperation, bool>? Barrier, Dictionary<CaptureId, ISymbol> Captures);

    private readonly record struct Event(ISymbol? Symbol, ISimpleAssignmentOperation? Store);
}
