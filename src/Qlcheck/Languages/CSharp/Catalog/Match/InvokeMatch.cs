// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis.CSharp;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

internal static class InvokeMatch
{
    public static void Report(WalkContext ctx, string id, string method, string? type) =>
        NamedNodeMatch.Report(ctx, id, SyntaxKind.InvocationExpression, (Names.Invocation, method), (Names.InvocationType, type));

    public static void Any(WalkContext ctx, string id, string[] methods)
    {
        foreach (var method in methods)
        {
            Report(ctx, id, method, null);
        }
    }
}
