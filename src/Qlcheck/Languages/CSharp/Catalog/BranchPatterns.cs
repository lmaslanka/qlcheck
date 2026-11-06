// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Qlcheck.Languages.CSharp.Catalog;

// Rows about blocks, branches and switch sections (plan 12).
internal static class BranchPatterns
{
    // A bare `{ ... }` statement inside another block. An empty one is no-empty-block's.
    public static void NestedBlock(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.Block))
        {
            if (node is BlockSyntax { Parent: BlockSyntax, Statements.Count: > 0 })
            {
                ctx.Report(id, node);
            }
        }
    }
}
