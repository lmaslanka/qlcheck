// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Qlcheck.Languages.CSharp.Catalog;

// Like Sonar's S1940: `!(a == b)` is `a != b` (plan 12). A relational operator is only inverted for integral, char,
// decimal and enum operands: with NaN, `!(a < b)` is not `a >= b`, and a user type's `<` need not come with `>=`.
internal static class InvertedBooleanPattern
{
    private static readonly Dictionary<SyntaxKind, string> Inverse = new()
    {
        [SyntaxKind.EqualsExpression] = "!=",
        [SyntaxKind.NotEqualsExpression] = "==",
        [SyntaxKind.LessThanExpression] = ">=",
        [SyntaxKind.LessThanOrEqualExpression] = ">",
        [SyntaxKind.GreaterThanExpression] = "<=",
        [SyntaxKind.GreaterThanOrEqualExpression] = "<",
    };

    public static void Apply(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.LogicalNotExpression))
        {
            if (node is PrefixUnaryExpressionSyntax { Operand: ParenthesizedExpressionSyntax { Expression: BinaryExpressionSyntax binary } }
                && Inverse.TryGetValue(binary.Kind(), out var inverse)
                && Invertible(ctx, binary))
            {
                ctx.Report(id, node, $"Use `{binary.Left} {inverse} {binary.Right}`.");
            }
        }
    }

    private static bool Invertible(WalkContext ctx, BinaryExpressionSyntax binary) =>
        binary.Kind() is SyntaxKind.EqualsExpression or SyntaxKind.NotEqualsExpression || (Ordered(ctx, binary.Left) && Ordered(ctx, binary.Right));

    private static bool Ordered(WalkContext ctx, ExpressionSyntax operand) =>
        ctx.Model.GetTypeInfo(operand).Type is { } type
        && (type.TypeKind == TypeKind.Enum
            || type.SpecialType is >= SpecialType.System_Char and <= SpecialType.System_Decimal);
}
