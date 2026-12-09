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

    // The value holds the same bytes on every run (`Is`), directly or through one local, or one static readonly field
    // with an initializer, that nothing else in the file writes or passes on (plans 15 and 32). `sinks` are the values
    // the calling row judges: passing the variable to one of them is not passing it on.
    public static bool IsFixedValue(WalkContext ctx, ExpressionSyntax value, IReadOnlySet<ExpressionSyntax> sinks)
    {
        if (Is(ctx.Model, value))
        {
            return true;
        }

        var symbol = Symbols.SymbolOf(ctx, value);
        if (symbol is not (ILocalSymbol or IFieldSymbol { IsStatic: true, IsReadOnly: true })
            || symbol.DeclaringSyntaxReferences is not [var reference]
            || reference.GetSyntax() is not VariableDeclaratorSyntax { Initializer.Value: var initializer }
            || IsWrittenOrPassedOn(ctx, symbol, sinks))
        {
            return false;
        }

        var model = ctx.Model.Compilation.GetSemanticModel(initializer.SyntaxTree);
        return Is(model, initializer);
    }

    // A reference in this file, other than a sink argument, that assigns the variable or one of its elements, or
    // passes it to a call that may fill it.
    private static bool IsWrittenOrPassedOn(WalkContext ctx, ISymbol symbol, IReadOnlySet<ExpressionSyntax> sinks) =>
        ctx.Tree.GetRoot().DescendantNodes()
            .OfType<IdentifierNameSyntax>()
            .Where(name => name.Identifier.ValueText == symbol.Name
                && SymbolEqualityComparer.Default.Equals(Symbols.SymbolOf(ctx, name), symbol))
            .Select(Outermost)
            .Any(reference => reference.Parent switch
            {
                ArgumentSyntax argument => !sinks.Contains(argument.Expression),
                AssignmentExpressionSyntax assignment => assignment.Left == reference,
                ElementAccessExpressionSyntax access => access.Parent is AssignmentExpressionSyntax assignment && assignment.Left == access,
                _ => false,
            });

    // `C.Field` for the `Field` in it, so its parent is the argument or assignment.
    private static ExpressionSyntax Outermost(IdentifierNameSyntax name) =>
        name.Parent is MemberAccessExpressionSyntax member && member.Name == name ? member : name;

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
