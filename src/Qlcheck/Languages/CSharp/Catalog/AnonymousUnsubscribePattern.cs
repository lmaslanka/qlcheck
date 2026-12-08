// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// no-anonymous-unsubscribe (plan 27, Syntax): a `-=` whose right side, parentheses removed, is a lambda, an anonymous
// method, or `new D(<lambda or anonymous method>)`. C# accepts a lambda after `-=` only for an event or a
// delegate-typed target, so no model is needed. Generated files are skipped. Finding on the right side; no replacement.
internal static class AnonymousUnsubscribePattern
{
    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var node in ctx.Nodes(SyntaxKind.SubtractAssignmentExpression))
        {
            var right = ((AssignmentExpressionSyntax)node).Right;
            if (IsAnonymous(Shapes.Unwrapped(right)))
            {
                ctx.Report(id, right);
            }
        }
    }

    private static bool IsAnonymous(ExpressionSyntax expression) =>
        expression switch
        {
            AnonymousFunctionExpressionSyntax => true,
            ObjectCreationExpressionSyntax { ArgumentList.Arguments: [var argument] } => Shapes.Unwrapped(argument.Expression) is AnonymousFunctionExpressionSyntax,
            _ => false,
        };
}
