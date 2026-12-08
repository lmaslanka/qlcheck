// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// LINQ calls by symbol (plan 25): an operator of `Enumerable`, `Queryable` or EF Core's
// `EntityFrameworkQueryableExtensions`, called as an extension or statically. A user method with a LINQ name is not.
internal static class LinqCalls
{
    private const string ExpressionType = "System.Linq.Expressions.Expression`1";

    private const int IndexedArity = 2;

    private static readonly Dictionary<string, LinqOwner> Owners = new(StringComparer.Ordinal)
    {
        ["System.Linq.Enumerable"] = LinqOwner.Enumerable,
        ["System.Linq.Queryable"] = LinqOwner.Queryable,
        ["Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions"] = LinqOwner.EntityFramework,
    };

    public static LinqCall? Resolve(SemanticModel model, InvocationExpressionSyntax invocation)
    {
        if (model.GetSymbolInfo(invocation).Symbol is not IMethodSymbol bound)
        {
            return null;
        }

        var method = bound.ReducedFrom ?? bound;
        return Owners.TryGetValue(Symbols.QualifiedName(method.ContainingType), out var owner) ? new LinqCall(method, owner) : null;
    }

    // `Where((x, i) => ...)` or `Select((x, i) => ...)`: the delegate also takes the element's index.
    public static bool IsIndexed(IMethodSymbol method)
    {
        if (method.Parameters is not [_, { Type: INamedTypeSymbol parameter }, ..])
        {
            return false;
        }

        var function = Symbols.QualifiedName(parameter) == ExpressionType ? parameter.TypeArguments[0] as INamedTypeSymbol : parameter;
        return function?.DelegateInvokeMethod?.Parameters.Length == IndexedArity;
    }
}
