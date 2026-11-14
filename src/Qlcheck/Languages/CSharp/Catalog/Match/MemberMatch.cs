// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis.CSharp;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

internal static class MemberMatch
{
    public static void Report(WalkContext ctx, string id, string member, string? type) =>
        NamedNodeMatch.Report(ctx, id, SyntaxKind.SimpleMemberAccessExpression, (Names.Member, member), (Names.MemberType, type));

    public static void Any(WalkContext ctx, string id, string[] members)
    {
        foreach (var member in members)
        {
            Report(ctx, id, member, null);
        }
    }
}
