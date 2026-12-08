// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// no-obsolete-base-type (plan 25): a class whose direct base type, by symbol, is one of the non-generic collection
// bases or `ApplicationException`. A class deriving from it through a user class is not reported again. Generated
// files are skipped. Finding on the base type in the base list; the detail names the replacement.
internal static class ObsoleteBaseTypePattern
{
    private const string CollectionDetail = "Derive from `Collection<T>` or use `List<T>`.";

    private const string DictionaryDetail = "Use `Dictionary<TKey, TValue>`.";

    private static readonly Dictionary<string, string> Replacements = new(StringComparer.Ordinal)
    {
        ["System.Collections.ArrayList"] = CollectionDetail,
        ["System.Collections.CollectionBase"] = CollectionDetail,
        ["System.Collections.Hashtable"] = DictionaryDetail,
        ["System.Collections.DictionaryBase"] = DictionaryDetail,
        ["System.Collections.ReadOnlyCollectionBase"] = "Derive from `ReadOnlyCollection<T>`.",
        ["System.ApplicationException"] = "Derive from `Exception`.",
    };

    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var node in ctx.Nodes(SyntaxKind.ClassDeclaration))
        {
            if (node is ClassDeclarationSyntax { BaseList.Types: [var first, ..] }
                && ctx.Model.GetTypeInfo(first.Type).Type is INamedTypeSymbol { TypeKind: TypeKind.Class } type
                && Replacements.TryGetValue(Symbols.QualifiedName(type), out var detail))
            {
                ctx.Report(id, first.Type, detail);
            }
        }
    }
}
