// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// Comparisons of an expression with the literal 0 or 1, either way round (plan 25): `s > 0`, `s != 0`, `s >= 1` test
// for elements; `s == 0`, `s < 1`, `s <= 0` for none; `s >= 0` is always true and `s < 0` always false for a size.
// Shared by redundant-empty-guard, prefer-any and collection-size-compare.
internal static class SizeComparisons
{
    public static SizeTest? Read(BinaryExpressionSyntax binary)
    {
        var left = Shapes.Unwrapped(binary.Left);
        var right = Shapes.Unwrapped(binary.Right);
        return (Literal(left), Literal(right)) switch
        {
            (null, { } value) => Classify(binary.Kind(), value) is { } kind ? new SizeTest(left, kind) : null,
            ({ } value, null) => Classify(Mirrored(binary.Kind()), value) is { } kind ? new SizeTest(right, kind) : null,
            _ => null,
        };
    }

    private static SizeTestKind? Classify(SyntaxKind kind, int value) =>
        (kind, value) switch
        {
            (SyntaxKind.GreaterThanExpression or SyntaxKind.NotEqualsExpression, 0) or (SyntaxKind.GreaterThanOrEqualExpression, 1) => SizeTestKind.NotEmpty,
            (SyntaxKind.EqualsExpression or SyntaxKind.LessThanOrEqualExpression, 0) or (SyntaxKind.LessThanExpression, 1) => SizeTestKind.Empty,
            (SyntaxKind.GreaterThanOrEqualExpression, 0) => SizeTestKind.AlwaysTrue,
            (SyntaxKind.LessThanExpression, 0) => SizeTestKind.AlwaysFalse,
            _ => null,
        };

    // The operator with its operands swapped: `0 < s` is `s > 0`.
    private static SyntaxKind Mirrored(SyntaxKind kind) =>
        kind switch
        {
            SyntaxKind.LessThanExpression => SyntaxKind.GreaterThanExpression,
            SyntaxKind.GreaterThanExpression => SyntaxKind.LessThanExpression,
            SyntaxKind.LessThanOrEqualExpression => SyntaxKind.GreaterThanOrEqualExpression,
            SyntaxKind.GreaterThanOrEqualExpression => SyntaxKind.LessThanOrEqualExpression,
            _ => kind,
        };

    private static int? Literal(ExpressionSyntax expression) =>
        expression is LiteralExpressionSyntax { Token.Value: int value } ? value : null;
}
