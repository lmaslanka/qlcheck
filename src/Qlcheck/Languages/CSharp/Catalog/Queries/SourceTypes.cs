// Copyright (c) qlcheck contributors.
using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;

namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// The types declared in a compilation's own source, nested types included (`compilation.Assembly.GlobalNamespace`
// holds source namespaces only), and which of them another source type derives from. Each built once per compilation.
internal static class SourceTypes
{
    private static readonly ConditionalWeakTable<Compilation, HashSet<ITypeSymbol>> Bases = new();

    public static IEnumerable<INamedTypeSymbol> All(Compilation compilation) => InNamespace(compilation.Assembly.GlobalNamespace);

    // Another type in the compilation's source has this type (any construction of it) as its base class.
    public static bool HasSubclass(Compilation compilation, INamedTypeSymbol type) =>
        Bases.GetValue(compilation, BuildBases).Contains(type.OriginalDefinition);

    private static HashSet<ITypeSymbol> BuildBases(Compilation compilation) =>
        All(compilation)
            .Select(type => type.BaseType?.OriginalDefinition)
            .OfType<ITypeSymbol>()
            .ToHashSet<ITypeSymbol>(SymbolEqualityComparer.Default);

    private static IEnumerable<INamedTypeSymbol> InNamespace(INamespaceSymbol ns) =>
        ns.GetTypeMembers().SelectMany(Nested).Concat(ns.GetNamespaceMembers().SelectMany(InNamespace));

    private static IEnumerable<INamedTypeSymbol> Nested(INamedTypeSymbol type) =>
        type.GetTypeMembers().SelectMany(Nested).Prepend(type);
}
