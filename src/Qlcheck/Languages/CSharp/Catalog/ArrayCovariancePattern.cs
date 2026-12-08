// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Qlcheck.Languages.CSharp.Catalog;

// no-array-covariance (plan 25, D9): an implicit reference conversion from one array type to a different one, read
// from `GetTypeInfo` (array `Type`, different array `ConvertedType`) and `GetConversion`: assignments, initializers,
// arguments, returns, conditional branches and collection elements. A cast that performs only such a conversion,
// `(object[])names`, is reported too; its conversion is on the `IConversionOperation`. Array type syntax is skipped
// (it would report the creation's conversion again). Generated files and files with compile errors are skipped.
// Finding on the converted expression or the cast; no replacement.
internal static class ArrayCovariancePattern
{
    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        var hasErrors = new Lazy<bool>(() => ctx.Model.GetDiagnostics().Any(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));
        foreach (var expression in ctx.Tree.GetRoot().DescendantNodes().OfType<ExpressionSyntax>())
        {
            if (expression is not ArrayTypeSyntax && IsCovariant(ctx.Model, expression) && !hasErrors.Value)
            {
                ctx.Report(id, expression);
            }
        }
    }

    private static bool IsCovariant(SemanticModel model, ExpressionSyntax expression)
    {
        if (expression is CastExpressionSyntax)
        {
            return model.GetOperation(expression) is IConversionOperation { Operand.Type: { } from, Type: { } to } conversion
                && IsArrayToArray(from, to)
                && conversion.Conversion is { IsImplicit: true, IsReference: true };
        }

        var info = model.GetTypeInfo(expression);
        return info is { Type: { } type, ConvertedType: { } converted }
            && IsArrayToArray(type, converted)
            && model.GetConversion(expression) is { IsImplicit: true, IsReference: true };
    }

    private static bool IsArrayToArray(ITypeSymbol from, ITypeSymbol to) =>
        from is IArrayTypeSymbol && to is IArrayTypeSymbol && !SymbolEqualityComparer.Default.Equals(from, to);
}
