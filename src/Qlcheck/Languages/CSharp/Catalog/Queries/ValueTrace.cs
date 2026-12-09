// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// Where a value was built (plan 24a, D14; shared by plan 37): through conversions, a local's initializer when the
// local is not written again before the use, and a read-only field's initializer, up to four steps. Null when a local
// or field cannot be followed; any other operation (a creation, a call, a parameter, a mutable field) is returned
// for the caller to judge.
internal static class ValueTrace
{
    // How many locals and fields a value is followed through.
    private const int TraceDepth = 4;

    public static IOperation? Origin(SemanticModel model, IOperation value, SyntaxNode use) => Origin(model, value, use, TraceDepth);

    private static IOperation? Origin(SemanticModel model, IOperation value, SyntaxNode use, int depth)
    {
        if (depth == 0)
        {
            return null;
        }

        return Unwrapped(value) switch
        {
            ILocalReferenceOperation { Local: var local } => Initializer(model, local) is { } initial && !LocalFacts.WrittenBetween(model, local, initial.Declarator, use)
                ? Origin(model, initial.Operation, use, depth - 1)
                : null,
            IFieldReferenceOperation { Field: { IsReadOnly: true } field } => Initializer(model, field) is { } initial
                ? Origin(model, initial.Operation, use, depth - 1)
                : null,
            var other => other,
        };
    }

    // The declarator and initializer of a local or field declared with one.
    private static (VariableDeclaratorSyntax Declarator, IOperation Operation)? Initializer(SemanticModel model, ISymbol symbol)
    {
        if (symbol.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() is not VariableDeclaratorSyntax { Initializer.Value: var value } declarator
            || !model.Compilation.ContainsSyntaxTree(value.SyntaxTree))
        {
            return null;
        }

        var operation = model.Compilation.GetSemanticModel(value.SyntaxTree).GetOperation(value);
        return operation is null ? null : (declarator, operation);
    }

    public static IOperation Unwrapped(IOperation operation) =>
        operation is IConversionOperation conversion ? Unwrapped(conversion.Operand) : operation;
}
