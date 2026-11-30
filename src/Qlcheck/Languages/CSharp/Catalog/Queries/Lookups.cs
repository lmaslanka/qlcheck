// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// Lookups (`CONTEXT.md`, plan 18): First, Single and Last with or without OrDefault on Enumerable, Queryable or EF
// Core's EntityFrameworkQueryableExtensions (the `...Async` forms too), and Find/FindAsync on List<T>, Array, DbSet<T>
// and DbContext. Classified by resolved method and containing type, never by name alone.
internal static class Lookups
{
    private const string AsyncSuffix = "Async";

    private const string IdName = "Id";

    private const string KeyAttribute = "System.ComponentModel.DataAnnotations.KeyAttribute";

    private static readonly HashSet<string> LinqTypes = new(StringComparer.Ordinal)
    {
        "System.Linq.Enumerable", "System.Linq.Queryable", "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions",
    };

    private static readonly HashSet<string> FindTypes = new(StringComparer.Ordinal)
    {
        "System.Collections.Generic.List`1", "System.Array", "Microsoft.EntityFrameworkCore.DbSet`1", "Microsoft.EntityFrameworkCore.DbContext",
    };

    private static readonly Dictionary<string, LookupKind> LinqKinds = new(StringComparer.Ordinal)
    {
        ["First"] = LookupKind.First,
        ["FirstOrDefault"] = LookupKind.FirstOrDefault,
        ["Single"] = LookupKind.Single,
        ["SingleOrDefault"] = LookupKind.SingleOrDefault,
        ["Last"] = LookupKind.Last,
        ["LastOrDefault"] = LookupKind.LastOrDefault,
    };

    private static readonly HashSet<LookupKind> OrDefaultKinds =
    [
        LookupKind.FirstOrDefault, LookupKind.SingleOrDefault, LookupKind.LastOrDefault, LookupKind.Find,
    ];

    public static LookupKind? Kind(SemanticModel model, InvocationExpressionSyntax invocation)
    {
        if (model.GetSymbolInfo(invocation).Symbol is not IMethodSymbol called)
        {
            return null;
        }

        var method = called.ReducedFrom ?? called;
        var owner = Symbols.QualifiedName(method.ContainingType);
        var name = method.Name.EndsWith(AsyncSuffix, StringComparison.Ordinal) ? method.Name[..^AsyncSuffix.Length] : method.Name;
        if (LinqTypes.Contains(owner) && LinqKinds.TryGetValue(name, out var kind))
        {
            return kind;
        }

        return name == nameof(LookupKind.Find) && FindTypes.Contains(owner) ? LookupKind.Find : null;
    }

    public static bool IsOrDefault(LookupKind kind) => OrDefaultKinds.Contains(kind);

    // The OrDefault lookup an expression holds: the call, `await` of it, parentheses, or a local initialised from one
    // and not written before this use. Null for anything else.
    public static InvocationExpressionSyntax? Result(SemanticModel model, ExpressionSyntax expression)
    {
        var value = Unwrapped(expression);
        var source = value is IdentifierNameSyntax name ? UnwrittenInitializer(model, name) : value;
        return source is not null ? OrDefaultCall(model, Unwrapped(source)) : null;
    }

    private static InvocationExpressionSyntax? OrDefaultCall(SemanticModel model, ExpressionSyntax value) =>
        value is InvocationExpressionSyntax call && Kind(model, call) is { } kind && IsOrDefault(kind) ? call : null;

    // The initialiser of the local this name reads, when nothing writes the local between its declaration and here.
    private static ExpressionSyntax? UnwrittenInitializer(SemanticModel model, IdentifierNameSyntax name)
    {
        if (model.GetSymbolInfo(name).Symbol is not ILocalSymbol { DeclaringSyntaxReferences: [var reference] } local
            || reference.GetSyntax() is not VariableDeclaratorSyntax { Initializer.Value: var initial } declarator)
        {
            return null;
        }

        return LocalFacts.WrittenBetween(model, local, declarator, name) ? null : initial;
    }

    // A key of the element type: a property named `Id` or `<TypeName>Id`, or marked [Key]. A foreign key such as
    // `CustomerId` on an `Order` is not one.
    public static bool IsKey(ITypeSymbol elementType, IPropertySymbol property) =>
        property.Name == IdName
        || property.Name == elementType.Name + IdName
        || property.GetAttributes().Any(attribute => attribute.AttributeClass is { } type && Symbols.QualifiedName(type) == KeyAttribute);

    private static ExpressionSyntax Unwrapped(ExpressionSyntax expression) =>
        expression switch
        {
            ParenthesizedExpressionSyntax parenthesized => Unwrapped(parenthesized.Expression),
            AwaitExpressionSyntax awaited => Unwrapped(awaited.Expression),
            _ => expression,
        };
}
