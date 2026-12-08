// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// Reads of the system clock (plan 24a): `DateTime.Now`, `DateTime.UtcNow`, `DateTime.Today`, `DateTimeOffset.Now`
// and `DateTimeOffset.UtcNow`, by symbol. Shared by datetime-utc, no-datetime-now-timing and testable-clock.
internal static class Clock
{
    private const string DateTimeOffsetType = "System.DateTimeOffset";

    private const string NowName = "Now";

    private const string UtcNowName = "UtcNow";

    private const string TodayName = "Today";

    // The clock property the expression reads, through parentheses, or null.
    public static ClockRead? Read(SemanticModel model, ExpressionSyntax expression) =>
        Unwrapped(expression) is MemberAccessExpressionSyntax access && model.GetSymbolInfo(access).Symbol is IPropertySymbol { IsStatic: true } property
            ? Of(property)
            : null;

    // The clock read the expression holds: the read itself, or the initializer of a local declared from one and not
    // written between its declaration and this use.
    public static (ClockRead Read, ExpressionSyntax Access)? Traced(SemanticModel model, ExpressionSyntax expression)
    {
        var value = Unwrapped(expression);
        if (Read(model, value) is { } read)
        {
            return (read, value);
        }

        if (model.GetSymbolInfo(value).Symbol is not ILocalSymbol local
            || local.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() is not VariableDeclaratorSyntax { Initializer.Value: var initializer } declarator
            || Read(model, initializer) is not { } initial
            || LocalFacts.WrittenBetween(model, local, declarator, value))
        {
            return null;
        }

        return (initial, Unwrapped(initializer));
    }

    // The expression with every parenthesis around it.
    public static ExpressionSyntax Outermost(ExpressionSyntax expression)
    {
        var current = expression;
        while (current.Parent is ParenthesizedExpressionSyntax parenthesized)
        {
            current = parenthesized;
        }

        return current;
    }

    public static ExpressionSyntax Unwrapped(ExpressionSyntax expression) =>
        expression is ParenthesizedExpressionSyntax parenthesized ? Unwrapped(parenthesized.Expression) : expression;

    private static ClockRead? Of(IPropertySymbol property)
    {
        var offset = Symbols.QualifiedName(property.ContainingType) == DateTimeOffsetType;
        if (!offset && property.ContainingType.SpecialType != SpecialType.System_DateTime)
        {
            return null;
        }

        return (property.Name, offset) switch
        {
            (NowName, false) => ClockRead.DateTimeNow,
            (UtcNowName, false) => ClockRead.DateTimeUtcNow,
            (TodayName, false) => ClockRead.DateTimeToday,
            (NowName, true) => ClockRead.DateTimeOffsetNow,
            (UtcNowName, true) => ClockRead.DateTimeOffsetUtcNow,
            _ => null,
        };
    }
}
