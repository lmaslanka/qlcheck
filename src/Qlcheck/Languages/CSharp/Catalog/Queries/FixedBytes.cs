// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// An expression whose bytes are the same on every run: a constant, a UTF-8 literal, an array or collection
// whose elements are all constants, `new byte[n]` (all zeros), or Encoding.X.GetBytes, Convert.FromBase64String
// or Convert.FromHexString of a constant string.
internal static class FixedBytes
{
    private const string EncodingType = "System.Text.Encoding";

    private const string ConvertType = "System.Convert";

    private const string GetBytesMethod = "GetBytes";

    private static readonly HashSet<string> ConvertDecoders = new(StringComparer.Ordinal) { "FromBase64String", "FromHexString" };

    public static bool Is(SemanticModel model, ExpressionSyntax expression) =>
        IsConstant(model, expression) || expression switch
        {
            ArrayCreationExpressionSyntax array => array.Initializer is null || AllConstant(model, array.Initializer),
            ImplicitArrayCreationExpressionSyntax array => AllConstant(model, array.Initializer),
            InitializerExpressionSyntax initializer => AllConstant(model, initializer),
            CollectionExpressionSyntax collection => collection.Elements.All(element =>
                element is ExpressionElementSyntax item && IsConstant(model, item.Expression)),
            InvocationExpressionSyntax invocation => DecodesConstant(model, invocation),
            _ => false,
        };

    private static bool IsConstant(SemanticModel model, ExpressionSyntax expression) =>
        expression.IsKind(SyntaxKind.Utf8StringLiteralExpression) || model.GetConstantValue(expression) is { HasValue: true, Value: not null };

    private static bool AllConstant(SemanticModel model, InitializerExpressionSyntax initializer) =>
        initializer.Expressions.All(item => IsConstant(model, item));

    private static bool DecodesConstant(SemanticModel model, InvocationExpressionSyntax invocation)
    {
        if (model.GetSymbolInfo(invocation).Symbol is not IMethodSymbol method
            || invocation.ArgumentList.Arguments is not [var argument]
            || model.GetConstantValue(argument.Expression).Value is not string)
        {
            return false;
        }

        return method.Name == GetBytesMethod
            ? Symbols.Is(method.ContainingType, EncodingType)
            : ConvertDecoders.Contains(method.Name) && Symbols.QualifiedName(method.ContainingType) == ConvertType;
    }
}
