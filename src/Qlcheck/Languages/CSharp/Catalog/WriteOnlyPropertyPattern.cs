// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// no-write-only-property (plan 28, CA1044, D14): a property or indexer whose symbol `IsWriteOnly` (a setter or init
// and no getter, inherited ones counted, so an override over a readable base is not one). Overrides and interface
// implementations are skipped: the declaration that fixes the shape is judged. All accessibilities. Generated files
// are skipped. Finding on the identifier, `this` for an indexer.
internal static class WriteOnlyPropertyPattern
{
    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var node in ctx.Nodes(SyntaxKind.PropertyDeclaration).Concat(ctx.Nodes(SyntaxKind.IndexerDeclaration)))
        {
            if (ctx.Model.GetDeclaredSymbol(node) is IPropertySymbol { IsWriteOnly: true, IsOverride: false } property
                && !Symbols.ImplementsInterface(property))
            {
                ctx.Report(id, node is IndexerDeclarationSyntax indexer ? indexer.ThisKeyword : ((PropertyDeclarationSyntax)node).Identifier);
            }
        }
    }
}
