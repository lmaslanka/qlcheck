// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Qlcheck.Languages.CSharp.Catalog;

// The shared walk of InvokeMatch and MemberMatch: nodes of one kind with a given name and, when one is given,
// a given receiver type.
internal static class NamedNodeMatch
{
    public static void Report(
        WalkContext ctx,
        string id,
        SyntaxKind kind,
        (Func<SyntaxNode, string> Of, string Expected) name,
        (Func<SyntaxNode, string> Of, string? Expected) type)
    {
        foreach (var node in ctx.Nodes(kind))
        {
            if (Same(name.Of(node), name.Expected) && (type.Expected is null || Same(type.Of(node), type.Expected)))
            {
                ctx.Report(id, node);
            }
        }
    }

    private static bool Same(string left, string right) =>
        string.Equals(left, right, StringComparison.Ordinal);
}
