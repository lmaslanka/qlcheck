// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Qlcheck.Languages.CSharp.Catalog;

// no-nan-compare (plan 24b, D8): `==`, `!=`, `<`, `<=`, `>`, `>=` on `float` or `double` with an operand whose constant
// value is NaN. Taken over from float-equality's NaN branch (plan 34): `==`/`!=` get `double.IsNaN(x)` /
// `!double.IsNaN(x)` (`float.IsNaN` for `float`), none when both sides are constant; the relational operators get no
// replacement, since what was meant is the author's call. Generated files are skipped. Finding on the comparison.
internal static class NanComparePattern
{
    private const string FloatKeyword = "float";

    private const string DoubleKeyword = "double";

    private static readonly SyntaxKind[] Comparisons =
    [
        SyntaxKind.EqualsExpression, SyntaxKind.NotEqualsExpression, SyntaxKind.LessThanExpression,
        SyntaxKind.LessThanOrEqualExpression, SyntaxKind.GreaterThanExpression, SyntaxKind.GreaterThanOrEqualExpression,
    ];

    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var node in Comparisons.SelectMany(ctx.Nodes))
        {
            if (node is BinaryExpressionSyntax binary && FloatOperandType(ctx.Model, binary) is { } type && HasNanOperand(ctx.Model, binary))
            {
                ctx.ReportWith(id, binary, Replacement(ctx.Model, binary, type));
            }
        }
    }

    // The `float` or `double` the comparison's operator takes, or null.
    public static ITypeSymbol? FloatOperandType(SemanticModel model, BinaryExpressionSyntax binary) =>
        model.GetSymbolInfo(binary).Symbol is IMethodSymbol { Parameters: [var left, _] }
        && left.Type.SpecialType is SpecialType.System_Single or SpecialType.System_Double
            ? left.Type
            : null;

    public static bool HasNanOperand(SemanticModel model, BinaryExpressionSyntax binary) =>
        IsNan(model, binary.Left) || IsNan(model, binary.Right);

    private static bool IsNan(SemanticModel model, ExpressionSyntax operand) =>
        model.GetConstantValue(operand) is { HasValue: true, Value: double or float } constant
        && double.IsNaN(Convert.ToDouble(constant.Value, System.Globalization.CultureInfo.InvariantCulture));

    private static string? Replacement(SemanticModel model, BinaryExpressionSyntax binary, ITypeSymbol type)
    {
        var leftNan = IsNan(model, binary.Left);
        if (!binary.IsKind(SyntaxKind.EqualsExpression) && !binary.IsKind(SyntaxKind.NotEqualsExpression)
            || leftNan && IsNan(model, binary.Right))
        {
            return null;
        }

        var value = leftNan ? binary.Right : binary.Left;
        var keyword = type.SpecialType == SpecialType.System_Single ? FloatKeyword : DoubleKeyword;
        var call = $"{keyword}.IsNaN({value.WithoutTrivia()})";
        return binary.IsKind(SyntaxKind.NotEqualsExpression) ? $"!{call}" : call;
    }
}
