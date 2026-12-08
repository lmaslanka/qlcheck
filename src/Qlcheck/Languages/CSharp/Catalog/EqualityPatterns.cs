// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// Rows about equality: how values are compared and how types define it (plan 12).
internal static class EqualityPatterns
{
    private const string EqualsName = "Equals";

    private const string GetHashCodeName = "GetHashCode";

    private const string EquatableName = "System.IEquatable`1";

    private const string NanMessage = "A comparison with `NaN` is always false (`!=` always true), even when the value is `NaN`. Use `double.IsNaN(x)` or `float.IsNaN(x)`.";

    private const string ToleranceDetail = "Compare the difference with a tolerance instead.";

    private const string FloatKeyword = "float";

    private const string DoubleKeyword = "double";

    // Like Sonar's S1244: `==` or `!=` on float or double operands, which rounding makes unreliable. A comparison
    // with a constant NaN gets its own message and an `IsNaN` replacement (plan 34, D8): a tolerance cannot help.
    public static void FloatEquality(WalkContext ctx, string id)
    {
        foreach (var kind in new[] { SyntaxKind.EqualsExpression, SyntaxKind.NotEqualsExpression })
        {
            foreach (var node in ctx.Nodes(kind))
            {
                if (node is BinaryExpressionSyntax binary && FloatOperandType(ctx.Model, binary) is { } type)
                {
                    ReportFloatComparison(ctx, id, binary, type);
                }
            }
        }
    }

    private static ITypeSymbol? FloatOperandType(SemanticModel model, BinaryExpressionSyntax binary) =>
        model.GetSymbolInfo(binary).Symbol is IMethodSymbol { Parameters: [var left, _] }
        && left.Type.SpecialType is SpecialType.System_Single or SpecialType.System_Double
            ? left.Type
            : null;

    private static void ReportFloatComparison(WalkContext ctx, string id, BinaryExpressionSyntax binary, ITypeSymbol type)
    {
        var leftNan = IsNan(ctx.Model, binary.Left);
        var rightNan = IsNan(ctx.Model, binary.Right);
        if (!leftNan && !rightNan)
        {
            ctx.Report(id, binary, ToleranceDetail);
            return;
        }

        var value = leftNan ? binary.Right : binary.Left;
        ctx.ReportCustom(id, binary, NanMessage, leftNan && rightNan ? null : IsNanCall(binary, type, value));
    }

    private static bool IsNan(SemanticModel model, ExpressionSyntax operand) =>
        model.GetConstantValue(operand) is { HasValue: true, Value: double or float } constant
        && double.IsNaN(Convert.ToDouble(constant.Value, System.Globalization.CultureInfo.InvariantCulture));

    private static string IsNanCall(BinaryExpressionSyntax binary, ITypeSymbol type, ExpressionSyntax value)
    {
        var keyword = type.SpecialType == SpecialType.System_Single ? FloatKeyword : DoubleKeyword;
        var call = $"{keyword}.IsNaN({value.WithoutTrivia()})";
        return binary.IsKind(SyntaxKind.NotEqualsExpression) ? $"!{call}" : call;
    }

    // `base.Equals(...)` or `base.GetHashCode()` inside an Equals or GetHashCode override, where the base method is
    // object's: reference equality, which the override exists to replace.
    public static void NoBaseEquals(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.InvocationExpression))
        {
            if (node is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Expression: BaseExpressionSyntax, Name.Identifier.Text: EqualsName or GetHashCodeName } } invocation
                && invocation.FirstAncestorOrSelf<MethodDeclarationSyntax>() is { Identifier.Text: EqualsName or GetHashCodeName } method
                && method.Modifiers.Any(SyntaxKind.OverrideKeyword)
                && ctx.Model.GetSymbolInfo(invocation).Symbol is IMethodSymbol { ContainingType.SpecialType: SpecialType.System_Object })
            {
                ctx.Report(id, invocation);
            }
        }
    }

    // A null check and an empty check of the same string, joined: `s == null || s.Length == 0`, or the negation
    // `s != null && s != ""`.
    public static void PreferIsNullOrEmpty(WalkContext ctx, string id)
    {
        foreach (var (kind, negated) in new[] { (SyntaxKind.LogicalOrExpression, false), (SyntaxKind.LogicalAndExpression, true) })
        {
            foreach (var node in ctx.Nodes(kind))
            {
                var binary = (BinaryExpressionSyntax)node;
                if (NullCheck(binary.Left, negated) is { } text
                    && EmptyCheck(binary.Right, negated) is { } checkedText
                    && SyntaxFactory.AreEquivalent(text, checkedText)
                    && ctx.Model.GetTypeInfo(text).Type?.SpecialType == SpecialType.System_String)
                {
                    var call = $"string.IsNullOrEmpty({text})";
                    ctx.Report(id, node, $"Use `{(negated ? "!" : string.Empty)}{call}`.");
                }
            }
        }
    }

    // Like Sonar's S3897: a public `Equals(T)` on a class or struct `T` that does not implement `IEquatable<T>`, so
    // generic collections never call it.
    public static void TypedEqualsInterface(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.MethodDeclaration))
        {
            if (ctx.Model.GetDeclaredSymbol(node) is IMethodSymbol { Name: EqualsName, IsStatic: false, DeclaredAccessibility: Accessibility.Public, ReturnType.SpecialType: SpecialType.System_Boolean, Parameters: [var other] } method
                && method.ContainingType is { IsRecord: false } type
                && SymbolEqualityComparer.Default.Equals(other.Type.OriginalDefinition, type.OriginalDefinition)
                && !IsEquatable(type))
            {
                ctx.Report(id, ((MethodDeclarationSyntax)node).Identifier, $"Implement `IEquatable<{type.Name}>`.");
            }
        }
    }

    // Like Sonar's S1698: `==` or `!=` that compares references, on a class that overrides `Equals` and so has a
    // value equality the operator skips. A comparison with null is fine.
    public static void UseEqualsNotOperator(WalkContext ctx, string id)
    {
        foreach (var kind in new[] { SyntaxKind.EqualsExpression, SyntaxKind.NotEqualsExpression })
        {
            foreach (var node in ctx.Nodes(kind))
            {
                var binary = (BinaryExpressionSyntax)node;
                if (ctx.Model.GetSymbolInfo(binary).Symbol is IMethodSymbol { MethodKind: MethodKind.BuiltinOperator, Parameters: [{ Type.SpecialType: SpecialType.System_Object }, _] }
                    && !IsNullLiteral(binary.Left) && !IsNullLiteral(binary.Right)
                    && (OverridesEquals(ctx.Model.GetTypeInfo(binary.Left).Type) ?? OverridesEquals(ctx.Model.GetTypeInfo(binary.Right).Type)) is { } type)
                {
                    ctx.Report(id, node, $"`{type.Name}` overrides `Equals`; call it, or `ReferenceEquals` if identity is meant.");
                }
            }
        }
    }

    private static bool IsNullLiteral(ExpressionSyntax expression) =>
        expression.IsKind(SyntaxKind.NullLiteralExpression) || expression.IsKind(SyntaxKind.DefaultLiteralExpression);

    // The class itself, when it or a base other than object overrides `Equals(object)`.
    private static ITypeSymbol? OverridesEquals(ITypeSymbol? type)
    {
        for (var current = type as INamedTypeSymbol; current is { TypeKind: TypeKind.Class, SpecialType: not SpecialType.System_Object }; current = current.BaseType)
        {
            if (current.GetMembers(EqualsName).OfType<IMethodSymbol>().Any(method => method is { IsOverride: true, Parameters: [{ Type.SpecialType: SpecialType.System_Object }] }))
            {
                return type;
            }
        }

        return null;
    }

    private static bool IsEquatable(INamedTypeSymbol type) =>
        type.AllInterfaces.Any(item => Symbols.QualifiedName(item) == EquatableName && SymbolEqualityComparer.Default.Equals(item.TypeArguments[0], type));

    // `x == null` or `x is null`; negated, `x != null` or `x is not null`.
    private static ExpressionSyntax? NullCheck(ExpressionSyntax expression, bool negated) =>
        expression switch
        {
            BinaryExpressionSyntax binary when binary.IsKind(negated ? SyntaxKind.NotEqualsExpression : SyntaxKind.EqualsExpression)
                && binary.Right.IsKind(SyntaxKind.NullLiteralExpression) => binary.Left,
            IsPatternExpressionSyntax { Pattern: ConstantPatternSyntax { Expression.RawKind: (int)SyntaxKind.NullLiteralExpression } } pattern when !negated => pattern.Expression,
            IsPatternExpressionSyntax { Pattern: UnaryPatternSyntax { Pattern: ConstantPatternSyntax { Expression.RawKind: (int)SyntaxKind.NullLiteralExpression } } } pattern when negated => pattern.Expression,
            _ => null,
        };

    // `x == ""`, `x == string.Empty` or `x.Length == 0`; negated, `!=` (or `x.Length > 0`). Gives `x`.
    private static ExpressionSyntax? EmptyCheck(ExpressionSyntax expression, bool negated)
    {
        if (expression is not BinaryExpressionSyntax binary)
        {
            return null;
        }

        var equality = binary.IsKind(negated ? SyntaxKind.NotEqualsExpression : SyntaxKind.EqualsExpression);
        if (equality && IsEmptyString(binary.Right))
        {
            return binary.Left;
        }

        var lengthTest = equality || (negated && binary.IsKind(SyntaxKind.GreaterThanExpression));
        return lengthTest
            && binary.Left is MemberAccessExpressionSyntax { Name.Identifier.Text: "Length" } length
            && binary.Right is LiteralExpressionSyntax { Token.ValueText: "0" }
            ? length.Expression
            : null;
    }

    private static bool IsEmptyString(ExpressionSyntax expression) =>
        expression is LiteralExpressionSyntax { RawKind: (int)SyntaxKind.StringLiteralExpression, Token.ValueText.Length: 0 }
            or MemberAccessExpressionSyntax { Expression: PredefinedTypeSyntax { Keyword.RawKind: (int)SyntaxKind.StringKeyword }, Name.Identifier.Text: "Empty" };
}
