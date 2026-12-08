// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// generic-collection (plan 25, D12): a type visible outside the assembly that itself declares an interface that is or
// extends the non-generic `IEnumerable`, while none of its interfaces is `IEnumerable<T>`. Only interfaces the type
// declares count, so a subclass of a reported type, or of `CollectionBase`, is not reported again. Interfaces are
// judged too. Generated files are skipped. Finding on the type's identifier, once over its partial declarations.
internal static class GenericCollectionPattern
{
    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var node in ctx.Nodes(SyntaxKind.ClassDeclaration).Concat(ctx.Nodes(SyntaxKind.StructDeclaration)).Concat(ctx.Nodes(SyntaxKind.InterfaceDeclaration)))
        {
            var declaration = (TypeDeclarationSyntax)node;
            if (ctx.Model.GetDeclaredSymbol(declaration) is { } type
                && type.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() == declaration
                && Symbols.IsVisibleOutsideAssembly(type)
                && IsNonGenericOnly(type))
            {
                ctx.Report(id, declaration.Identifier);
            }
        }
    }

    private static bool IsNonGenericOnly(INamedTypeSymbol type) =>
        type.Interfaces.Any(declared => declared.SpecialType == SpecialType.System_Collections_IEnumerable
                || declared.AllInterfaces.Any(inner => inner.SpecialType == SpecialType.System_Collections_IEnumerable))
        && !type.AllInterfaces.Any(candidate => candidate.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IEnumerable_T);
}
