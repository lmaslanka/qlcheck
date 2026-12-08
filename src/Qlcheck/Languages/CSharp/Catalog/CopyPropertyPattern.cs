// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// no-collection-copy-property (plan 25, D1, D2): a property getter (expression body, `get => ...`, or a `get` block
// that is a single `return`) whose value is a new collection: `Enumerable.ToArray()`/`ToList()`, `List<T>.ToArray()`,
// an array's `Clone()` (under a cast too), or `new List<T>(e)` / `HashSet<T>` / `Dictionary<TKey, TValue>` with a
// collection argument, whatever the receiver. A getter with more statements (a snapshot under `lock`) is not reported.
// Generated files are skipped. Finding on the copying call; no replacement.
internal static class CopyPropertyPattern
{
    private const string CloneMethod = "Clone";

    private const string ListType = "System.Collections.Generic.List`1";

    private const string EnumerableInterface = "System.Collections.IEnumerable";

    private static readonly HashSet<string> CopyMethods = new(StringComparer.Ordinal) { "ToArray", "ToList" };

    private static readonly HashSet<string> CopyTypes = new(StringComparer.Ordinal)
    {
        ListType, "System.Collections.Generic.HashSet`1", "System.Collections.Generic.Dictionary`2",
    };

    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var node in ctx.Nodes(SyntaxKind.PropertyDeclaration))
        {
            if (Returned((PropertyDeclarationSyntax)node) is { } value && Copy(ctx.Model, value) is { } copy)
            {
                ctx.Report(id, copy);
            }
        }
    }

    // The expression the getter returns, when that is all it does.
    private static ExpressionSyntax? Returned(PropertyDeclarationSyntax property)
    {
        if (property.ExpressionBody is { } body)
        {
            return body.Expression;
        }

        return property.AccessorList?.Accessors.FirstOrDefault(accessor => accessor.IsKind(SyntaxKind.GetAccessorDeclaration)) switch
        {
            { ExpressionBody: { } arrow } => arrow.Expression,
            { Body.Statements: [ReturnStatementSyntax { Expression: { } returned }] } => returned,
            _ => null,
        };
    }

    // The copying call or creation, through parentheses and casts.
    private static ExpressionSyntax? Copy(SemanticModel model, ExpressionSyntax value)
    {
        var current = Shapes.Unwrapped(value);
        while (current is CastExpressionSyntax cast)
        {
            current = Shapes.Unwrapped(cast.Expression);
        }

        return current switch
        {
            InvocationExpressionSyntax invocation when IsCopyCall(model, invocation) => invocation,
            BaseObjectCreationExpressionSyntax { ArgumentList.Arguments: [var argument] } creation when IsCopyCreation(model, creation, argument) => creation,
            _ => null,
        };
    }

    private static bool IsCopyCall(SemanticModel model, InvocationExpressionSyntax invocation)
    {
        if (LinqCalls.Resolve(model, invocation) is { Owner: LinqOwner.Enumerable } linq)
        {
            return CopyMethods.Contains(linq.Method.Name);
        }

        return model.GetSymbolInfo(invocation).Symbol is IMethodSymbol { ContainingType: { } owner } method
            && (method.Name == CloneMethod && owner.SpecialType == SpecialType.System_Array
                || CopyMethods.Contains(method.Name) && Symbols.QualifiedName(owner) == ListType);
    }

    private static bool IsCopyCreation(SemanticModel model, BaseObjectCreationExpressionSyntax creation, ArgumentSyntax argument) =>
        model.GetTypeInfo(creation).Type is { } type
        && CopyTypes.Contains(Symbols.QualifiedName(type))
        && model.GetTypeInfo(argument.Expression).Type is { } source
        && Symbols.Is(source, EnumerableInterface);
}
