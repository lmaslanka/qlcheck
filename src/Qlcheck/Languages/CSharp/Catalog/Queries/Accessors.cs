// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// The simple shapes of property accessors (plan 28: auto-property, accessor-expected-field): a getter that returns one
// name, a setter that assigns `value` to one.
internal static class Accessors
{
    internal const string ValueName = "value";

    // `F` in `get => F` or `get { return F; }`, `this.F` included.
    public static ExpressionSyntax? Returned(AccessorDeclarationSyntax getter) =>
        FieldName(getter switch
        {
            { ExpressionBody.Expression: var expression } => expression,
            { Body.Statements: [ReturnStatementSyntax { Expression: { } returned }] } => returned,
            _ => null,
        });

    // `F` in `set => F = value` or `set { F = value; }`.
    public static ExpressionSyntax? AssignedFromValue(AccessorDeclarationSyntax setter) =>
        (setter switch
        {
            { ExpressionBody.Expression: var expression } => expression,
            { Body.Statements: [ExpressionStatementSyntax { Expression: var statement }] } => statement,
            _ => null,
        }) is AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression, Right: IdentifierNameSyntax { Identifier.ValueText: ValueName } } assignment
            ? FieldName(assignment.Left)
            : null;

    // `F` or `this.F`: the name, or null for any other expression.
    public static ExpressionSyntax? FieldName(ExpressionSyntax? expression) =>
        expression switch
        {
            IdentifierNameSyntax name => name,
            MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } member => member.Name,
            _ => null,
        };
}
