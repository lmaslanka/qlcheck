// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// no-datetime-now-timing (plan 24a): `Now - start` or `Now.Subtract(start)` where the left side reads `Now` or
// `UtcNow` of `DateTime` or `DateTimeOffset` and `start` is a local declared from such a read in the same body and not
// written since (D6; a field start is not judged). Generated files are skipped, and the row is silent where
// testable-clock runs (D3). Finding on the subtraction.
internal static class NowTimingPattern
{
    private const string SubtractMethod = "Subtract";

    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text) || ctx.IsSelected(TestableClockPattern.Id))
        {
            return;
        }

        foreach (var timing in Timings(ctx))
        {
            ctx.Report(id, timing.Node);
        }
    }

    // Each timing subtraction, with its two clock reads: the `Now` side and the start local's initializer.
    internal static IEnumerable<(SyntaxNode Node, ExpressionSyntax Now, ExpressionSyntax Start)> Timings(WalkContext ctx)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.SubtractExpression))
        {
            var subtraction = (BinaryExpressionSyntax)node;
            if (Timing(ctx, subtraction.Left, subtraction.Right) is { } start)
            {
                yield return (subtraction, Shapes.Unwrapped(subtraction.Left), start);
            }
        }

        foreach (var node in ctx.Nodes(SyntaxKind.InvocationExpression))
        {
            if (node is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: SubtractMethod } member, ArgumentList.Arguments: [var argument] }
                && Timing(ctx, member.Expression, argument.Expression) is { } start)
            {
                yield return (node, Shapes.Unwrapped(member.Expression), start);
            }
        }
    }

    // The start local's clock read, when `now - start` measures elapsed time.
    private static ExpressionSyntax? Timing(WalkContext ctx, ExpressionSyntax now, ExpressionSyntax start) =>
        IsMoment(Clock.Read(ctx.Model, now))
        && Shapes.Unwrapped(start) is IdentifierNameSyntax
        && Clock.Traced(ctx.Model, start) is { } traced
        && IsMoment(traced.Read)
            ? traced.Access
            : null;

    // `Now` or `UtcNow`; `Today` has no time of day to measure with.
    private static bool IsMoment(ClockRead? read) => read is not null and not ClockRead.DateTimeToday;
}
