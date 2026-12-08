// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;

namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// Entity keys declared by attribute (plan 22): DataAnnotations' `[Key]` on a property and EF Core's `[PrimaryKey]` on
// a class, by symbol, so MessagePack's `[Key(0)]` and similar never match. A fluent `HasKey` is not read.
internal static class EntityKeys
{
    private const string KeyAttribute = "System.ComponentModel.DataAnnotations.KeyAttribute";

    private const string PrimaryKeyAttribute = "Microsoft.EntityFrameworkCore.PrimaryKeyAttribute";

    public static bool HasKey(IPropertySymbol property) => property.GetAttributes().Any(IsKey);

    public static bool IsKey(AttributeData attribute) => IsKeyType(attribute.AttributeClass);

    public static bool IsKeyType(INamedTypeSymbol? type) => type is not null && Symbols.QualifiedName(type) == KeyAttribute;

    // The `[PrimaryKey]` on the type or one of its base types, or null.
    public static AttributeData? PrimaryKey(INamedTypeSymbol type)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            var primaryKey = current.GetAttributes().FirstOrDefault(attribute => attribute.AttributeClass is { } attributeType && Symbols.QualifiedName(attributeType) == PrimaryKeyAttribute);
            if (primaryKey is not null)
            {
                return primaryKey;
            }
        }

        return null;
    }

    // The property names a `[PrimaryKey]` lists: its first argument and the `params` rest.
    public static IReadOnlyList<string> Names(AttributeData primaryKey) =>
        primaryKey.ConstructorArguments
            .SelectMany(argument => argument.Kind == TypedConstantKind.Array ? argument.Values : [argument])
            .Select(value => value.Value)
            .OfType<string>()
            .ToList();

    // The `[Key]` properties the type inherits from base types declared in source.
    public static int InheritedKeyCount(INamedTypeSymbol type)
    {
        var count = 0;
        for (var current = type.BaseType; current is not null && current.Locations.Any(location => location.IsInSource); current = current.BaseType)
        {
            count += current.GetMembers().OfType<IPropertySymbol>().Count(HasKey);
        }

        return count;
    }
}
