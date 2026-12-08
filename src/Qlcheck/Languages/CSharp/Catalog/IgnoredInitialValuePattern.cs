// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.FlowAnalysis;
using Microsoft.CodeAnalysis.Operations;
using Qlcheck.Languages.CSharp.Catalog.Dataflow;

namespace Qlcheck.Languages.CSharp.Catalog;

// no-ignored-initial-value (plan 28, D11, D12): a by-value parameter of a body's owner that the body stores to and
// that is not live on entry, so no path reads the value the caller passed. `Liveness` counts compound assignments,
// increments, `??=`, deconstruction and `out`/`ref` arguments as reads. Parameters named inside a lambda, local
// function, query, catch, filter or `finally` are left alone (the graph cannot show their liveness), as are lambda
// and local-function parameters (not the owner's). Generated files are skipped. Finding on the first store in source
// order.
internal static class IgnoredInitialValuePattern
{
    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        var relevant = ctx.Dataflow.Graphs.Where((_, tokens) => tokens.Any(token => token.IsKind(SyntaxKind.EqualsToken)));
        foreach (var body in relevant)
        {
            if (body.Owner is null)
            {
                continue;
            }

            var entry = Liveness.Analyze(body.Graph).LiveIn[0];
            var stores = Stores(body.Graph);
            foreach (var parameter in body.Owner.Parameters.Where(parameter => parameter.RefKind == RefKind.None && !entry.Contains(parameter)))
            {
                if (stores.TryGetValue(parameter, out var first) && !IsNamedOpaquely(ctx, body.Declaration, parameter))
                {
                    ctx.Report(id, first.Syntax);
                }
            }
        }
    }

    // The first simple store to each parameter in source order.
    private static Dictionary<IParameterSymbol, ISimpleAssignmentOperation> Stores(ControlFlowGraph graph)
    {
        var first = new Dictionary<IParameterSymbol, ISimpleAssignmentOperation>(SymbolEqualityComparer.Default);
        var stores = graph.Blocks
            .SelectMany(block => block.Operations)
            .SelectMany(operation => operation.DescendantsAndSelf())
            .OfType<ISimpleAssignmentOperation>()
            .Where(store => !store.IsRef)
            .OrderBy(store => store.Syntax.SpanStart);
        foreach (var store in stores)
        {
            if (store.Target is IParameterReferenceOperation { Parameter: var parameter })
            {
                first.TryAdd(parameter, store);
            }
        }

        return first;
    }

    private static bool IsNamedOpaquely(WalkContext ctx, SyntaxNode declaration, IParameterSymbol parameter) =>
        declaration.DescendantNodes()
            .OfType<IdentifierNameSyntax>()
            .Where(name => name.Identifier.ValueText == parameter.Name)
            .Any(name => SymbolEqualityComparer.Default.Equals(ctx.Model.GetSymbolInfo(name).Symbol, parameter)
                && Liveness.IsOpaque(name));
}
