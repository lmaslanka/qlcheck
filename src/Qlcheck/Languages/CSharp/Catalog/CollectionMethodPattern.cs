// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// LINQ calls that a collection method does better (plan 12), resolved to System.Linq.Enumerable or Queryable:
// `Any(x => x == v)` is `Contains(v)`, and on a `List<T>` or an array `Any(p)` is `Exists(p)` and `All(p)` is
// `TrueForAll(p)`. Contains compares with Equals, so only operands whose `==` means the same are reported:
// enums, strings and primitives other than float and double (Equals finds NaN, `==` does not).
internal static class CollectionMethodPattern
{
    private const string AnyName = "Any";

    private const string AllName = "All";

    private const string EnumerableName = "System.Linq.Enumerable";

    private const string QueryableName = "System.Linq.Queryable";

    private const string ListName = "System.Collections.Generic.List`1";

    public static void Contains(WalkContext ctx, string id)
    {
        foreach (var (invocation, receiver) in Calls(ctx, AnyName, QueryableName))
        {
            if (ContainsArgument(ctx, invocation) is { } value)
            {
                ctx.Report(id, invocation, $"Use `{receiver}.Contains({value})`.");
            }
        }
    }

    public static void Exists(WalkContext ctx, string id) => Replace(ctx, id, AnyName, "Exists");

    public static void TrueForAll(WalkContext ctx, string id) => Replace(ctx, id, AllName, "TrueForAll");

    private static void Replace(WalkContext ctx, string id, string linqName, string method)
    {
        foreach (var (invocation, receiver) in Calls(ctx, linqName))
        {
            if (invocation.ArgumentList.Arguments is not [{ Expression: var predicate }] || ContainsArgument(ctx, invocation) is not null)
            {
                continue;
            }

            var replacement = ctx.Model.GetTypeInfo(((MemberAccessExpressionSyntax)invocation.Expression).Expression).Type switch
            {
                IArrayTypeSymbol { IsSZArray: true } => $"Array.{method}({receiver}, {predicate})",
                INamedTypeSymbol type when Symbols.QualifiedName(type) == ListName => $"{receiver}.{method}({predicate})",
                _ => null,
            };
            if (replacement is not null)
            {
                ctx.Report(id, invocation, $"Use `{replacement}`.");
            }
        }
    }

    // `receiver.name(...)` calls that bind to Enumerable, or to the extra LINQ type when one is given.
    private static IEnumerable<(InvocationExpressionSyntax Invocation, string Receiver)> Calls(WalkContext ctx, string name, string? extraType = null)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.InvocationExpression))
        {
            if (node is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax member } invocation
                && member.Name.Identifier.Text == name
                && ctx.Model.GetSymbolInfo(invocation).Symbol is IMethodSymbol method
                && IsLinq(method, extraType))
            {
                yield return (invocation, member.Expression.ToString());
            }
        }
    }

    private static bool IsLinq(IMethodSymbol method, string? extraType) =>
        Symbols.QualifiedName(method.ContainingType) is var type && (type == EnumerableName || type == extraType);

    // The `v` of `Any(x => x == v)` or `Any(x => v == x)`, when `v` does not use `x` and `==` compares values.
    private static string? ContainsArgument(WalkContext ctx, InvocationExpressionSyntax invocation)
    {
        if (invocation.ArgumentList.Arguments is not [{ Expression: var argument }])
        {
            return null;
        }

        var (parameter, body) = argument switch
        {
            SimpleLambdaExpressionSyntax lambda => (lambda.Parameter.Identifier.Text, lambda.Body),
            ParenthesizedLambdaExpressionSyntax { ParameterList.Parameters: [var single] } lambda => (single.Identifier.Text, lambda.Body),
            _ => (null, null),
        };
        if (parameter is null || body is not BinaryExpressionSyntax { RawKind: (int)SyntaxKind.EqualsExpression } equals)
        {
            return null;
        }

        var value = (IsParameter(equals.Left, parameter), IsParameter(equals.Right, parameter)) switch
        {
            (true, _) => equals.Right,
            (_, true) => equals.Left,
            _ => null,
        };
        if (value is null || Uses(value, parameter) || !ComparesValues(ctx.Model.GetTypeInfo(equals.Left).Type))
        {
            return null;
        }

        return value.ToString();
    }

    private static bool IsParameter(ExpressionSyntax expression, string parameter) =>
        expression is IdentifierNameSyntax identifier && identifier.Identifier.Text == parameter;

    private static bool Uses(ExpressionSyntax expression, string parameter) =>
        expression.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>().Any(identifier => identifier.Identifier.Text == parameter);

    private static bool ComparesValues(ITypeSymbol? type) =>
        type is not null
        && (type.TypeKind == TypeKind.Enum
            || type.SpecialType is >= SpecialType.System_Boolean and <= SpecialType.System_Decimal or SpecialType.System_String);
}
