// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// prefer-any (plan 25): an emptiness test (`SizeComparisons`: `> 0`, `== 0` and the rest) of a `Count()` or
// `LongCount()` on `Enumerable` or `Queryable`, with or without a predicate, or of an awaited EF Core
// `CountAsync()`/`LongCountAsync()` (D3). A predicate-less `Count()` on a receiver with a `Count` or `Length` property
// is not reported: it reads the property (D4). Always `Any`, never `Exists` (D5). Generated files are skipped. Finding
// on the comparison; replacement `xs.Any(args)`, `!xs.Any(args)` or the `await ... AnyAsync(args)` forms.
internal static class PreferAnyPattern
{
    private const string AnyMethod = "Any";

    private const string AnyAsyncMethod = "AnyAsync";

    private static readonly HashSet<string> CountMethods = new(StringComparer.Ordinal) { "Count", "LongCount" };

    private static readonly HashSet<string> CountAsyncMethods = new(StringComparer.Ordinal) { "CountAsync", "LongCountAsync" };

    private static readonly HashSet<string> SizeProperties = new(StringComparer.Ordinal) { "Count", "Length" };

    private static readonly SyntaxKind[] Comparisons =
    [
        SyntaxKind.GreaterThanExpression, SyntaxKind.GreaterThanOrEqualExpression, SyntaxKind.LessThanExpression,
        SyntaxKind.LessThanOrEqualExpression, SyntaxKind.EqualsExpression, SyntaxKind.NotEqualsExpression,
    ];

    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var node in Comparisons.SelectMany(ctx.Nodes))
        {
            if (SizeComparisons.Read((BinaryExpressionSyntax)node) is { Kind: SizeTestKind.Empty or SizeTestKind.NotEmpty } test
                && Any(ctx.Model, test.Size) is { } any)
            {
                ctx.ReportWith(id, node, test.Kind == SizeTestKind.Empty ? $"!{any}" : any);
            }
        }
    }

    // The `Any` form of a counting call, or null when the size is not one.
    private static string? Any(SemanticModel model, ExpressionSyntax size)
    {
        var call = size is AwaitExpressionSyntax awaitExpression ? awaitExpression.Expression : size;
        var awaited = call != size;
        if (call is not InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax member } invocation
            || LinqCalls.Resolve(model, invocation) is not { } linq
            || !IsCount(linq, awaited)
            || IsCountedCollection(model, invocation, member, linq.Method))
        {
            return null;
        }

        var any = invocation.WithExpression(member.WithName(SyntaxFactory.IdentifierName(awaited ? AnyAsyncMethod : AnyMethod))).WithoutTrivia();
        return awaited ? $"await {any}" : any.ToString();
    }

    private static bool IsCount(LinqCall call, bool awaited) =>
        awaited
            ? call.Owner == LinqOwner.EntityFramework && CountAsyncMethods.Contains(call.Method.Name)
            : call.Owner is LinqOwner.Enumerable or LinqOwner.Queryable && CountMethods.Contains(call.Method.Name);

    // D4: `list.Count()` with no predicate reads `list.Count`.
    private static bool IsCountedCollection(SemanticModel model, InvocationExpressionSyntax invocation, MemberAccessExpressionSyntax member, IMethodSymbol method)
    {
        if (method.Parameters.Length != 1)
        {
            return false;
        }

        var receiver = invocation.ArgumentList.Arguments.Count == 1 && model.GetSymbolInfo(invocation).Symbol is IMethodSymbol { ReducedFrom: null }
            ? invocation.ArgumentList.Arguments[0].Expression
            : member.Expression;
        return model.GetTypeInfo(receiver).Type is { } type && HasSizeProperty(type);
    }

    private static bool HasSizeProperty(ITypeSymbol type) =>
        type is IArrayTypeSymbol
        || type.AllInterfaces.Prepend(type).Concat(BaseTypes(type))
            .Any(candidate => candidate.GetMembers().OfType<IPropertySymbol>().Any(property => !property.IsStatic && SizeProperties.Contains(property.Name)));

    private static IEnumerable<ITypeSymbol> BaseTypes(ITypeSymbol type)
    {
        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            yield return current;
        }
    }
}
