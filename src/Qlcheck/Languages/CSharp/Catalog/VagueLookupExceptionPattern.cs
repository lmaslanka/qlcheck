// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// vague-lookup-exception (plan 18): code throws its own exception for a missing OrDefault lookup result, and every
// constructor argument is a constant (literal, const, nameof, constant interpolation) or there are none, so the
// message cannot name the key. Two forms (D4): `lookup ?? throw new X(...)`, and `if (x is null) ... throw new X(...);`
// (also `== null`) where `x` holds the lookup and the branch ends with the throw. Test files are skipped (D2).
internal static class VagueLookupExceptionPattern
{
    public static void Apply(WalkContext ctx, string id)
    {
        if (ctx.IsTestFile)
        {
            return;
        }

        foreach (var node in ctx.Nodes(SyntaxKind.CoalesceExpression).Concat(ctx.Nodes(SyntaxKind.IfStatement)))
        {
            var (tested, thrown) = node switch
            {
                BinaryExpressionSyntax { Right: ThrowExpressionSyntax throwExpression } coalesce => (coalesce.Left, throwExpression.Expression),
                IfStatementSyntax ifStatement => (NullTested(ifStatement.Condition), LastThrow(ifStatement.Statement)),
                _ => (null, null),
            };
            if (tested is not null
                && thrown is BaseObjectCreationExpressionSyntax creation
                && IsVague(ctx, creation)
                && Lookups.Result(ctx.Model, tested) is not null)
            {
                ctx.Report(id, creation);
            }
        }
    }

    // `x` in `x is null`, `x == null` or `null == x`.
    private static ExpressionSyntax? NullTested(ExpressionSyntax condition) =>
        condition switch
        {
            IsPatternExpressionSyntax { Pattern: ConstantPatternSyntax { Expression: var constant } } test when IsNull(constant) => test.Expression,
            BinaryExpressionSyntax { RawKind: (int)SyntaxKind.EqualsExpression } equals when IsNull(equals.Right) => equals.Left,
            BinaryExpressionSyntax { RawKind: (int)SyntaxKind.EqualsExpression } equals when IsNull(equals.Left) => equals.Right,
            _ => null,
        };

    private static bool IsNull(ExpressionSyntax expression) => expression.IsKind(SyntaxKind.NullLiteralExpression);

    // The exception a branch ends by throwing.
    private static ExpressionSyntax? LastThrow(StatementSyntax branch) =>
        branch switch
        {
            BlockSyntax { Statements: [.., ThrowStatementSyntax last] } => last.Expression,
            ThrowStatementSyntax only => only.Expression,
            _ => null,
        };

    private static bool IsVague(WalkContext ctx, BaseObjectCreationExpressionSyntax creation) =>
        creation.ArgumentList?.Arguments.All(argument => ctx.Model.GetConstantValue(argument.Expression).HasValue) ?? true;
}
