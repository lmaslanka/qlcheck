// Copyright (c) qlcheck contributors.
using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;

namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// The EF Core entity types of a compilation: each `T` of a `DbSet<T>` property declared on a source type derived
// from `DbContext`. Built once per compilation. Models registered only through `modelBuilder.Entity<T>()` are
// not found.
internal static class EntityTypes
{
    private const string DbContextType = "Microsoft.EntityFrameworkCore.DbContext";

    private const string DbSetType = "Microsoft.EntityFrameworkCore.DbSet`1";

    private static readonly ConditionalWeakTable<Compilation, HashSet<ITypeSymbol>> Index = new();

    // The type, or one of its base types, is an entity type.
    public static bool IsEntity(Compilation compilation, ITypeSymbol? type)
    {
        var entities = Index.GetValue(compilation, BuildIndex);
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (entities.Contains(current.OriginalDefinition))
            {
                return true;
            }
        }

        return false;
    }

    private static HashSet<ITypeSymbol> BuildIndex(Compilation compilation) =>
        SourceTypes(compilation.Assembly.GlobalNamespace)
            .Where(IsDbContext)
            .SelectMany(context => context.GetMembers().OfType<IPropertySymbol>())
            .Select(property => property.Type)
            .OfType<INamedTypeSymbol>()
            .Where(type => Symbols.QualifiedName(type) == DbSetType && type.TypeArguments.Length == 1)
            .Select(set => set.TypeArguments[0].OriginalDefinition)
            .ToHashSet<ITypeSymbol>(SymbolEqualityComparer.Default);

    private static bool IsDbContext(INamedTypeSymbol type) =>
        type.BaseType is not null && Symbols.Is(type.BaseType, DbContextType);

    private static IEnumerable<INamedTypeSymbol> SourceTypes(INamespaceSymbol ns)
    {
        foreach (var type in ns.GetTypeMembers().SelectMany(Nested))
        {
            yield return type;
        }

        foreach (var child in ns.GetNamespaceMembers().SelectMany(SourceTypes))
        {
            yield return child;
        }
    }

    private static IEnumerable<INamedTypeSymbol> Nested(INamedTypeSymbol type) =>
        type.GetTypeMembers().SelectMany(Nested).Prepend(type);
}
