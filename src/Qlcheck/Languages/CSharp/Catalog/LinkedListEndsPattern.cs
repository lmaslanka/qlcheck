// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// prefer-linked-list-ends (plan 25, D14): `Enumerable.First()` or `Last()` with no predicate on a
// `LinkedList<T>`, which is not an `IList<T>`, so `Last()` walks the whole list. Generated files are skipped.
// Finding on the call; replacement the node property's value, `x.Last!.Value` where nullable warnings are on at the
// call and `x.Last.Value` where they are off, so the fix raises neither nullable Finding.
internal static class LinkedListEndsPattern
{
    private const string LinkedListType = "System.Collections.Generic.LinkedList`1";

    private static readonly HashSet<string> Ends = new(StringComparer.Ordinal) { "First", "Last" };

    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var node in ctx.Nodes(SyntaxKind.InvocationExpression))
        {
            var invocation = (InvocationExpressionSyntax)node;
            if (LinqCalls.Resolve(ctx.Model, invocation) is { Owner: LinqOwner.Enumerable, Method: { Parameters.Length: 1 } method }
                && Ends.Contains(method.Name)
                && LinkedList(ctx.Model, invocation) is { } receiver)
            {
                var forgiving = ctx.Model.GetNullableContext(invocation.SpanStart).WarningsEnabled() ? "!" : string.Empty;
                ctx.ReportWith(id, invocation, $"{receiver.WithoutTrivia()}.{method.Name}{forgiving}.Value");
            }
        }
    }

    // The source of the call when it is a `LinkedList<T>`.
    private static ExpressionSyntax? LinkedList(SemanticModel model, InvocationExpressionSyntax invocation) =>
        Receiver(invocation) is { } receiver && model.GetTypeInfo(receiver).Type is { } type && Symbols.QualifiedName(type) == LinkedListType
            ? receiver
            : null;

    // `ll` in `ll.Last()` or `Enumerable.Last(ll)`.
    private static ExpressionSyntax? Receiver(InvocationExpressionSyntax invocation) =>
        invocation switch
        {
            { ArgumentList.Arguments: [var source] } => source.Expression,
            { Expression: MemberAccessExpressionSyntax member } => member.Expression,
            _ => null,
        };
}
