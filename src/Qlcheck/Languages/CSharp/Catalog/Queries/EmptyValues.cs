// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// A value that stands for "nothing" (plan 20): what code returns when it absorbs a failure or a missing result.
internal static class EmptyValues
{
    private static readonly HashSet<string> EmptyFactories = new(StringComparer.Ordinal)
    {
        "System.Array.Empty", "System.Linq.Enumerable.Empty",
    };

    private static readonly HashSet<string> TaskFactories = new(StringComparer.Ordinal)
    {
        "System.Threading.Tasks.Task.FromResult", "System.Threading.Tasks.ValueTask.FromResult",
    };

    private const string EnumerableInterface = "System.Collections.IEnumerable";

    // `null`, `default`, `""`, `string.Empty`, `[]`, `Array.Empty<T>()`, `Enumerable.Empty<T>()`, a new collection with
    // no arguments or elements, or `Task.FromResult` of one of these.
    public static bool Is(SemanticModel model, ExpressionSyntax expression)
    {
        var value = Unwrapped(expression);
        return value switch
        {
            LiteralExpressionSyntax literal => literal.Kind() is SyntaxKind.NullLiteralExpression or SyntaxKind.DefaultLiteralExpression
                || (literal.IsKind(SyntaxKind.StringLiteralExpression) && literal.Token.ValueText.Length == 0),
            DefaultExpressionSyntax => true,
            CollectionExpressionSyntax collection => collection.Elements.Count == 0,
            BaseObjectCreationExpressionSyntax creation => IsNewEmptyCollection(model, creation),
            MemberAccessExpressionSyntax => model.GetSymbolInfo(value).Symbol is IFieldSymbol { Name: nameof(string.Empty), ContainingType.SpecialType: SpecialType.System_String },
            InvocationExpressionSyntax call => IsEmptyCall(model, call),
            _ => false,
        };
    }

    private static bool IsNewEmptyCollection(SemanticModel model, BaseObjectCreationExpressionSyntax creation) =>
        creation.ArgumentList is null or { Arguments.Count: 0 }
        && creation.Initializer is null or { Expressions.Count: 0 }
        && model.GetTypeInfo(creation).Type is { SpecialType: not SpecialType.System_String } type
        && Symbols.Is(type, EnumerableInterface);

    private static bool IsEmptyCall(SemanticModel model, InvocationExpressionSyntax call)
    {
        if (model.GetSymbolInfo(call).Symbol is not IMethodSymbol method)
        {
            return false;
        }

        var name = $"{Symbols.QualifiedName(method.ContainingType)}.{method.Name}";
        return EmptyFactories.Contains(name)
            || (TaskFactories.Contains(name) && call.ArgumentList.Arguments is [var argument] && Is(model, argument.Expression));
    }

    private static ExpressionSyntax Unwrapped(ExpressionSyntax expression) =>
        expression switch
        {
            ParenthesizedExpressionSyntax parenthesized => Unwrapped(parenthesized.Expression),
            PostfixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.SuppressNullableWarningExpression } suppressed => Unwrapped(suppressed.Operand),
            _ => expression,
        };
}
