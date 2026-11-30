// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Qlcheck.Languages.CSharp.Catalog;

// redundant-cast (plan 19, revived from the plan 01 backlog): a cast `(T)e`, or `e as T` (D6), whose conversion is an
// identity conversion and where `e`'s type is `T` including nullable annotations and tuple element names, so
// `(string?)s`, `(string)maybe` and tuple renames are kept. Not when `e` has no type (lambdas, method groups, `null`,
// `default`) or either type is `dynamic`, and not for `float` or `double`, where a cast to the same type may round
// extended precision. A file with compile errors gives nothing (ADR 0003). Finding on the cast; the replacement is `e` when it
// is a name, member access, invocation, literal or parenthesized expression. Test files are included (D7).
internal static class RedundantCastPattern
{
    private static readonly SymbolDisplayFormat ExactFormat = SymbolDisplayFormat.FullyQualifiedFormat
        .AddMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    public static void Apply(WalkContext ctx, string id)
    {
        var hasErrors = new Lazy<bool>(() => ctx.Model.GetDiagnostics().Any(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));
        var casts = ctx.Nodes(SyntaxKind.CastExpression).Concat(ctx.Nodes(SyntaxKind.AsExpression)).Cast<ExpressionSyntax>();
        foreach (var cast in casts)
        {
            var (operand, type) = cast is CastExpressionSyntax explicitCast
                ? (explicitCast.Expression, explicitCast.Type)
                : (((BinaryExpressionSyntax)cast).Left, (TypeSyntax)((BinaryExpressionSyntax)cast).Right);
            if (!IsIdentity(ctx.Model, cast, operand, type) || hasErrors.Value)
            {
                continue;
            }

            ctx.ReportWith(id, cast, IsPrimary(operand) ? operand.ToString() : null);
        }
    }

    // The cast is an identity conversion and the operand's type, as the flow analysis sees it here, is exactly the
    // written type. The conversion's own type follows the flow state (`(string)maybe` is a `string?`), so the top-level
    // annotation is read from the syntax: `T?` or not.
    private static bool IsIdentity(SemanticModel model, ExpressionSyntax cast, ExpressionSyntax operand, TypeSyntax type) =>
        model.GetOperation(cast) is IConversionOperation { Conversion.IsIdentity: true }
        && model.GetTypeInfo(operand).Type is { } source
        && model.GetTypeInfo(type).Type is { } target
        && source.TypeKind is not (TypeKind.Dynamic or TypeKind.Error)
        && source.SpecialType is not (SpecialType.System_Single or SpecialType.System_Double)
        && SameTopLevel(source, type)
        && Exact(source) == Exact(target);

    private static bool SameTopLevel(ITypeSymbol source, TypeSyntax type) =>
        source.IsValueType
        || source.NullableAnnotation == NullableAnnotation.None
        || source.NullableAnnotation == (type is NullableTypeSyntax ? NullableAnnotation.Annotated : NullableAnnotation.NotAnnotated);

    // The type with nested nullable annotations and tuple element names, without the top-level annotation.
    private static string Exact(ITypeSymbol type) =>
        type.WithNullableAnnotation(NullableAnnotation.None).ToDisplayString(ExactFormat);

    private static bool IsPrimary(ExpressionSyntax operand) =>
        operand is SimpleNameSyntax
            or MemberAccessExpressionSyntax
            or InvocationExpressionSyntax
            or LiteralExpressionSyntax
            or ParenthesizedExpressionSyntax
            or ThisExpressionSyntax;
}
