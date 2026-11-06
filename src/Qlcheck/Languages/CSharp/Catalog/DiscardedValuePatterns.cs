// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Qlcheck.Languages.CSharp.Catalog;

// Rows about values that are made and then dropped (plan 12).
internal static class DiscardedValuePatterns
{
    // Like Sonar's S1848: `new Foo(...);` as a statement. Work done only for its side effects belongs in a method.
    public static void UseCreatedObject(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.ExpressionStatement))
        {
            if (node is ExpressionStatementSyntax { Expression: ObjectCreationExpressionSyntax creation })
            {
                ctx.Report(id, creation);
            }
        }
    }
}
