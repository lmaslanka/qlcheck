// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// single-orderby (plan 25, D7): an `OrderBy`, `OrderByDescending`, `Order` or `OrderDescending` (`Enumerable` or
// `Queryable`) whose receiver chain, walked back through non-indexed `Where` and `Select` and through `ThenBy` /
// `ThenByDescending`, reaches another of those orderings. Any other call stops the walk. Method chains only (D8).
// Generated files are skipped. Finding on the later ordering's name; the detail gives the order it sorts in today; no
// replacement.
internal static class SingleOrderByPattern
{
    private const string ThenBy = "ThenBy";

    private const string ThenByDescending = "ThenByDescending";

    private const string Descending = "Descending";

    private static readonly HashSet<string> Orderings = new(StringComparer.Ordinal) { "OrderBy", "OrderByDescending", "Order", "OrderDescending" };

    private static readonly HashSet<string> Passed = new(StringComparer.Ordinal) { "Where", "Select", ThenBy, ThenByDescending };

    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var node in ctx.Nodes(SyntaxKind.InvocationExpression))
        {
            if (node is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax member } invocation
                && Ordering(ctx.Model, invocation) is { } later
                && EarlierOrdering(ctx.Model, member.Expression) is { } earlier)
            {
                var then = earlier.EndsWith(Descending, StringComparison.Ordinal) ? ThenByDescending : ThenBy;
                ctx.Report(id, member.Name, $"Today this sorts like `{later}(...).{then}(...)`.");
            }
        }
    }

    // The ordering's name when the call is one of the four on `Enumerable` or `Queryable`.
    private static string? Ordering(SemanticModel model, InvocationExpressionSyntax invocation) =>
        LinqCalls.Resolve(model, invocation) is { Owner: LinqOwner.Enumerable or LinqOwner.Queryable } call && Orderings.Contains(call.Method.Name)
            ? call.Method.Name
            : null;

    private static string? EarlierOrdering(SemanticModel model, ExpressionSyntax receiver)
    {
        var current = Shapes.Unwrapped(receiver);
        while (current is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax member } invocation
            && LinqCalls.Resolve(model, invocation) is { } call)
        {
            if (Orderings.Contains(call.Method.Name))
            {
                return call.Method.Name;
            }

            if (!Passed.Contains(call.Method.Name) || LinqCalls.IsIndexed(call.Method))
            {
                return null;
            }

            current = Shapes.Unwrapped(member.Expression);
        }

        return null;
    }
}
