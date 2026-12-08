// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// no-datetime-now-timing (plan 24a): `Now - start` or `Now.Subtract(start)` where the left side reads `Now` or
// `UtcNow` of `DateTime` or `DateTimeOffset` and `start` is a local declared from such a read in the same body and not
// written since (D6; a field start is not judged). Generated files are skipped. Finding on the subtraction.
internal static class NowTimingPattern
{
    private const string SubtractMethod = "Subtract";

    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var node in ctx.Nodes(SyntaxKind.SubtractExpression))
        {
            var subtraction = (BinaryExpressionSyntax)node;
            if (IsTiming(ctx, subtraction.Left, subtraction.Right))
            {
                ctx.Report(id, subtraction);
            }
        }

        foreach (var node in ctx.Nodes(SyntaxKind.InvocationExpression))
        {
            if (node is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: SubtractMethod } member, ArgumentList.Arguments: [var argument] }
                && IsTiming(ctx, member.Expression, argument.Expression))
            {
                ctx.Report(id, node);
            }
        }
    }

    private static bool IsTiming(WalkContext ctx, ExpressionSyntax now, ExpressionSyntax start) =>
        IsMoment(Clock.Read(ctx.Model, now))
        && Clock.Unwrapped(start) is IdentifierNameSyntax
        && IsMoment(Clock.Traced(ctx.Model, start)?.Read);

    // `Now` or `UtcNow`; `Today` has no time of day to measure with.
    private static bool IsMoment(ClockRead? read) => read is not null and not ClockRead.DateTimeToday;
}
