// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// filter-before-sort (plan 25): an `Enumerable.Where` whose receiver is an `Enumerable` ordering call (`OrderBy`,
// `OrderByDescending`, `ThenBy`, `ThenByDescending`, `Order`, `OrderDescending`): `Where` keeps order and the sort is
// stable, so filtering first gives the same result. Not the indexed `Where`, not `Queryable` (the database plans both
// the same), method chains only (D8). Generated files are skipped. Finding on the `Where` name; the detail names the
// first ordering call of the run; no replacement.
internal static class FilterBeforeSortPattern
{
    private const string WhereMethod = "Where";

    private static readonly HashSet<string> Orderings = new(StringComparer.Ordinal)
    {
        "OrderBy", "OrderByDescending", "ThenBy", "ThenByDescending", "Order", "OrderDescending",
    };

    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var node in ctx.Nodes(SyntaxKind.InvocationExpression))
        {
            if (node is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: WhereMethod } member } where
                && LinqCalls.Resolve(ctx.Model, where) is { Owner: LinqOwner.Enumerable } call
                && !LinqCalls.IsIndexed(call.Method)
                && FirstOrdering(ctx.Model, member.Expression) is { } first)
            {
                ctx.Report(id, member.Name, $"Move `Where` before `{first}(...)`.");
            }
        }
    }

    // The name of the first ordering call in the run of orderings the expression ends with, or null.
    private static string? FirstOrdering(SemanticModel model, ExpressionSyntax receiver)
    {
        string? first = null;
        var current = Shapes.Unwrapped(receiver);
        while (current is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax member } invocation
            && LinqCalls.Resolve(model, invocation) is { Owner: LinqOwner.Enumerable } call
            && Orderings.Contains(call.Method.Name))
        {
            first = call.Method.Name;
            current = Shapes.Unwrapped(member.Expression);
        }

        return first;
    }
}
