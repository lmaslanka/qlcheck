// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// single-key-attribute (plan 22): more than one DataAnnotations `[Key]` in a class, counting properties inherited
// from source base classes; EF Core rejects it. Skipped when the class or a base has `[PrimaryKey]` (D10).
// Generated files are skipped (D15). One Finding on each `[Key]` after the first.
internal static class SingleKeyPattern
{
    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var node in ctx.Nodes(SyntaxKind.ClassDeclaration).Concat(ctx.Nodes(SyntaxKind.RecordDeclaration)))
        {
            if (ctx.Model.GetDeclaredSymbol(node) is not INamedTypeSymbol type || EntityKeys.PrimaryKey(type) is not null)
            {
                continue;
            }

            var seen = EntityKeys.InheritedKeyCount(type);
            foreach (var key in KeyAttributes(ctx, (TypeDeclarationSyntax)node))
            {
                if (seen++ > 0)
                {
                    ctx.Report(id, key);
                }
            }
        }
    }

    // The `[Key]` attribute of each of the type's own properties that has one, in declaration order.
    private static IEnumerable<AttributeSyntax> KeyAttributes(WalkContext ctx, TypeDeclarationSyntax type) =>
        type.Members
            .OfType<PropertyDeclarationSyntax>()
            .Select(property => property.AttributeLists
                .SelectMany(list => list.Attributes)
                .FirstOrDefault(attribute => EntityKeys.IsKeyType(Symbols.SymbolOf(ctx, attribute)?.ContainingType)))
            .OfType<AttributeSyntax>();
}
