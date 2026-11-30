// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// redundant-empty-guard (plan 19): an `if` with no `else` whose then-branch is exactly one `foreach` over a stable
// expression `E` (alone or the only statement of a block), and whose condition only tests that `E` has elements:
// `E.Count > 0` (also `!= 0`, `>= 1`, `0 < E.Count`), the same with `Length` or `Enumerable.Count()`, or
// `Enumerable.Any()` with no predicate. A null check joined by `&&` (`E != null && ...`, `E is not null && ...`) or
// written as `E?.Count > 0` / `E?.Any() == true` is reported too, with advice to keep only the null check (D1); the bare
// test gets the `foreach` as replacement. Test files are included (D7).
internal static class RedundantEmptyGuardPattern
{
    private const string CountMember = "Count";

    private const string LengthMember = "Length";

    private const string AnyMethod = "Any";

    private const string EnumerableType = "System.Linq.Enumerable";

    public static void Apply(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.IfStatement))
        {
            var ifStatement = (IfStatementSyntax)node;
            if (ifStatement.Else is not null
                || Loop(ifStatement.Statement) is not { } loop
                || !LookupGuards.IsStable(loop.Expression)
                || Guard(ctx.Model, ifStatement.Condition, loop.Expression) is not { } withNullCheck)
            {
                continue;
            }

            if (withNullCheck)
            {
                var advice = $"Keep only the null check: `if ({loop.Expression} is not null) foreach ...`.";
                ctx.ReportCustom(id, ifStatement, $"{ctx.Message(id)} {advice}");
            }
            else
            {
                ctx.ReportWith(id, ifStatement, Dedented(loop, ifStatement));
            }
        }
    }

    // The branch's only statement, when it is a `foreach`.
    private static CommonForEachStatementSyntax? Loop(StatementSyntax statement) =>
        statement switch
        {
            CommonForEachStatementSyntax loop => loop,
            BlockSyntax { Statements: [CommonForEachStatementSyntax loop] } => loop,
            _ => null,
        };

    // Whether the condition is an emptiness test on `collection`: false when it is the test alone, true when it also
    // tests `collection` for null, null when it is something else.
    private static bool? Guard(SemanticModel model, ExpressionSyntax condition, ExpressionSyntax collection)
    {
        var current = Unparenthesized(condition);
        if (current is BinaryExpressionSyntax { RawKind: (int)SyntaxKind.LogicalAndExpression } and)
        {
            return IsNullCheck(Unparenthesized(and.Left), collection) && IsEmptinessTest(model, Unparenthesized(and.Right), collection)
                ? true
                : null;
        }

        if (IsEmptinessTest(model, current, collection))
        {
            return false;
        }

        return IsConditionalEmptinessTest(model, current, collection) ? true : null;
    }

    private static bool IsNullCheck(ExpressionSyntax expression, ExpressionSyntax collection) =>
        expression switch
        {
            BinaryExpressionSyntax { RawKind: (int)SyntaxKind.NotEqualsExpression } test when IsNull(test.Right) => LookupGuards.Same(test.Left, collection),
            BinaryExpressionSyntax { RawKind: (int)SyntaxKind.NotEqualsExpression } test when IsNull(test.Left) => LookupGuards.Same(test.Right, collection),
            IsPatternExpressionSyntax { Pattern: UnaryPatternSyntax { RawKind: (int)SyntaxKind.NotPattern, Pattern: ConstantPatternSyntax constant } } test
                when IsNull(constant.Expression) => LookupGuards.Same(test.Expression, collection),
            _ => false,
        };

    // `E.Count > 0` and its equivalents, or `E.Any()`.
    private static bool IsEmptinessTest(SemanticModel model, ExpressionSyntax expression, ExpressionSyntax collection)
    {
        if (expression is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax member } invocation)
        {
            return IsEnumerableCall(model, invocation, AnyMethod) && LookupGuards.Same(member.Expression, collection);
        }

        return CountSide(expression) is { } count
            && count is MemberAccessExpressionSyntax or InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax }
            && IsCount(model, count)
            && LookupGuards.Same(Receiver(count), collection);
    }

    // `E?.Count > 0` and its equivalents, or `E?.Any() == true`.
    private static bool IsConditionalEmptinessTest(SemanticModel model, ExpressionSyntax expression, ExpressionSyntax collection)
    {
        if (expression is BinaryExpressionSyntax { RawKind: (int)SyntaxKind.EqualsExpression } equals
            && Other(equals, SyntaxKind.TrueLiteralExpression) is ConditionalAccessExpressionSyntax { WhenNotNull: InvocationExpressionSyntax any } access)
        {
            return IsEnumerableCall(model, any, AnyMethod) && LookupGuards.Same(access.Expression, collection);
        }

        return CountSide(expression) is ConditionalAccessExpressionSyntax { WhenNotNull: var count } conditional
            && count is MemberBindingExpressionSyntax or InvocationExpressionSyntax { Expression: MemberBindingExpressionSyntax }
            && IsCount(model, count)
            && LookupGuards.Same(conditional.Expression, collection);
    }

    // The side of a comparison that is tested for being above zero: `c > 0`, `c != 0`, `c >= 1`, `0 < c`, `0 != c`,
    // `1 <= c`.
    private static ExpressionSyntax? CountSide(ExpressionSyntax expression)
    {
        if (expression is not BinaryExpressionSyntax binary)
        {
            return null;
        }

        var left = Unparenthesized(binary.Left);
        var right = Unparenthesized(binary.Right);
        return (binary.Kind(), Literal(left), Literal(right)) switch
        {
            (SyntaxKind.GreaterThanExpression or SyntaxKind.NotEqualsExpression, _, 0) => left,
            (SyntaxKind.GreaterThanOrEqualExpression, _, 1) => left,
            (SyntaxKind.LessThanExpression or SyntaxKind.NotEqualsExpression, 0, _) => right,
            (SyntaxKind.LessThanOrEqualExpression, 1, _) => right,
            _ => null,
        };
    }

    private static int? Literal(ExpressionSyntax expression) =>
        expression is LiteralExpressionSyntax { Token.Value: int value } ? value : null;

    // A `Count` or `Length` property, or `Enumerable.Count()` with no predicate.
    private static bool IsCount(SemanticModel model, ExpressionSyntax count) =>
        count is InvocationExpressionSyntax invocation
            ? IsEnumerableCall(model, invocation, CountMember)
            : model.GetSymbolInfo(count).Symbol is IPropertySymbol { Name: CountMember or LengthMember };

    private static bool IsEnumerableCall(SemanticModel model, InvocationExpressionSyntax invocation, string name) =>
        invocation.ArgumentList.Arguments.Count == 0
        && model.GetSymbolInfo(invocation).Symbol is IMethodSymbol { ReducedFrom: { } method }
        && method.Name == name
        && Symbols.QualifiedName(method.ContainingType) == EnumerableType;

    private static ExpressionSyntax Receiver(ExpressionSyntax count) =>
        count switch
        {
            InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax member } => member.Expression,
            MemberAccessExpressionSyntax member => member.Expression,
            _ => count,
        };

    private static ExpressionSyntax? Other(BinaryExpressionSyntax binary, SyntaxKind literal) =>
        (binary.Left.IsKind(literal), binary.Right.IsKind(literal)) switch
        {
            (false, true) => binary.Left,
            (true, false) => binary.Right,
            _ => null,
        };

    private static bool IsNull(ExpressionSyntax expression) => expression.IsKind(SyntaxKind.NullLiteralExpression);

    private static ExpressionSyntax Unparenthesized(ExpressionSyntax expression) =>
        expression is ParenthesizedExpressionSyntax parenthesized ? Unparenthesized(parenthesized.Expression) : expression;

    // The loop's text, its later lines moved left by as much as the loop is indented past the `if`.
    private static string Dedented(CommonForEachStatementSyntax loop, IfStatementSyntax ifStatement)
    {
        var shift = loop.GetLocation().GetLineSpan().StartLinePosition.Character
            - ifStatement.GetLocation().GetLineSpan().StartLinePosition.Character;
        var lines = loop.ToString().Split('\n');
        if (shift <= 0 || lines.Length == 1)
        {
            return loop.ToString();
        }

        var moved = lines.Skip(1).Select(line => line[Math.Min(shift, line.Length - line.TrimStart(' ').Length)..]);
        return string.Join('\n', lines.Take(1).Concat(moved));
    }
}
