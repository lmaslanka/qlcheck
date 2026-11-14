// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Qlcheck.Languages.CSharp.Catalog;

internal static class KindMatch
{
    public static void One(WalkContext ctx, string id, SyntaxKind kind)
    {
        foreach (var node in ctx.Nodes(kind))
        {
            ctx.Report(id, node);
        }
    }

    // The nodes of one kind that match.
    public static void Where(WalkContext ctx, string id, SyntaxKind kind, Func<SyntaxNode, bool> match)
    {
        foreach (var node in ctx.Nodes(kind))
        {
            if (match(node))
            {
                ctx.Report(id, node);
            }
        }
    }

    public static void Any(WalkContext ctx, string id, SyntaxKind[] kinds)
    {
        foreach (var kind in kinds)
        {
            One(ctx, id, kind);
        }
    }
}
