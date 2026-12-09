// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// redundant-type-test (plan 19): `x is T`, `x is not T` or `x is T t` (D2) where the static type `S` of `x` already
// converts to `T` by identity or an implicit reference conversion, or `S` is `Nullable<T>`. For a reference type or a
// nullable value type the test is only a null check; for a non-nullable value type it is always true (`is not T` on
// one does not compile). Type parameters and `dynamic` are excluded. Read from the operation tree, so `is not T` is
// found however it parses. A file with compile errors gives nothing (ADR 0003). Finding on the `is` expression, no
// replacement; the detail names the null test to write instead, one the project's C# version compiles (plan 36:
// `!(x is null)` below C# 9, and below C# 8 also in place of `x is { } t`). Test files are included (D7).
internal static class RedundantTypeTestPattern
{
    public static void Apply(WalkContext ctx, string id)
    {
        var hasErrors = new Lazy<bool>(() => ctx.Model.GetDiagnostics().Any(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));
        var tests = ctx.Nodes(SyntaxKind.IsExpression).Concat(ctx.Nodes(SyntaxKind.IsPatternExpression));
        foreach (var node in tests)
        {
            if (Read(ctx.Model.GetOperation(node)) is not { } test
                || !IsRedundant(ctx.Model.Compilation, test.Value, test.Type)
                || hasErrors.Value)
            {
                continue;
            }

            ctx.ReportCustom(id, node, $"{ctx.Message(id)} {Detail(ctx, test, Tested(node))}");
        }
    }

    // The tested value's type, the type it is tested for, whether the test is negated, and the declared name.
    private static (ITypeSymbol Value, ITypeSymbol Type, bool Negated, string? Declared)? Read(IOperation? operation) =>
        operation switch
        {
            IIsTypeOperation { ValueOperand.Type: { } value } test => (value, test.TypeOperand, test.IsNegated, null),
            IIsPatternOperation { Value.Type: { } value, Pattern: ITypePatternOperation pattern } => (value, pattern.MatchedType, false, null),
            IIsPatternOperation { Value.Type: { } value, Pattern: INegatedPatternOperation { Pattern: ITypePatternOperation pattern } } =>
                (value, pattern.MatchedType, true, null),
            IIsPatternOperation { Value.Type: { } value, Pattern: IDeclarationPatternOperation { MatchesNull: false, MatchedType: { } matched, DeclaredSymbol: { } declared } } =>
                (value, matched, false, declared.Name),
            _ => null,
        };

    private static ExpressionSyntax Tested(SyntaxNode node) =>
        node is IsPatternExpressionSyntax pattern ? pattern.Expression : ((BinaryExpressionSyntax)node).Left;

    private static bool IsRedundant(Compilation compilation, ITypeSymbol value, ITypeSymbol tested)
    {
        if (IsOpen(value) || IsOpen(tested))
        {
            return false;
        }

        if (value.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
        {
            return value is INamedTypeSymbol { TypeArguments: [var underlying] }
                && SymbolEqualityComparer.Default.Equals(underlying, tested);
        }

        var conversion = compilation.ClassifyConversion(value, tested);
        return conversion.IsIdentity || (conversion.IsImplicit && conversion.IsReference);
    }

    private static bool IsOpen(ITypeSymbol type) =>
        type.TypeKind is TypeKind.TypeParameter or TypeKind.Dynamic or TypeKind.Error;

    private static string Detail(WalkContext ctx, (ITypeSymbol Value, ITypeSymbol Type, bool Negated, string? Declared) test, ExpressionSyntax value)
    {
        if (test.Value.IsValueType && test.Value.OriginalDefinition.SpecialType != SpecialType.System_Nullable_T)
        {
            return $"`{value}` is a non-nullable value type, so this test is always true: drop it.";
        }

        var nullTest = (test.Negated, test.Declared) switch
        {
            (true, _) => $"`{value} is null`",
            (false, { } name) when CSharpFeatures.Allow(ctx, CSharpFeatures.RecursivePattern) => $"`{value} is {{ }} {name}`",
            (false, { } name) => $"`!({value} is null)` and use `{value}` for `{name}`",
            _ when CSharpFeatures.Allow(ctx, CSharpFeatures.NotPattern) => $"`{value} is not null`",
            _ => $"`!({value} is null)`",
        };
        return $"Here it is a null check: write {nullTest}.";
    }
}
