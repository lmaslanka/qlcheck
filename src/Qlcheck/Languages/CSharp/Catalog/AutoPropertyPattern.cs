// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// auto-property (plan 28, redundant-code family, D7): a non-abstract, non-partial property with exactly a `get` that
// returns a field `F` (`F` or `this.F`) and a `set` or `init` that assigns `value` to it, block or expression form,
// where `F` is private, not `volatile`, attribute-free, of the same static-ness and exactly the property's type, and
// every reference to `F` in every part of the type (`MemberReferences`) is inside those two accessors. A field
// initializer is allowed. Generated files are skipped. Finding on the property identifier; no replacement, since the
// field must go too.
internal static class AutoPropertyPattern
{
    private const string ValueName = "value";

    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var node in ctx.Nodes(SyntaxKind.PropertyDeclaration))
        {
            var declaration = (PropertyDeclarationSyntax)node;
            if (Wrapper(ctx.Model, declaration) is var (field, getter, setter) && OnlyUsedIn(ctx, field, getter, setter))
            {
                ctx.Report(id, declaration.Identifier);
            }
        }
    }

    // The field the property's two accessors read and assign, when it is a plain backing field.
    private static (IFieldSymbol Field, AccessorDeclarationSyntax Getter, AccessorDeclarationSyntax Setter)? Wrapper(SemanticModel model, PropertyDeclarationSyntax declaration)
    {
        if (Accessors(declaration) is not var (getter, setter)
            || model.GetDeclaredSymbol(declaration) is not { IsAbstract: false } property
            || Returned(getter) is not { } read
            || Assigned(setter) is not { } written)
        {
            return null;
        }

        return model.GetSymbolInfo(read).Symbol is IFieldSymbol field
            && SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(written).Symbol, field)
            && IsPlainBackingField(field, property)
                ? (field, getter, setter)
                : null;
    }

    private static (AccessorDeclarationSyntax Getter, AccessorDeclarationSyntax Setter)? Accessors(PropertyDeclarationSyntax declaration) =>
        !declaration.Modifiers.Any(SyntaxKind.PartialKeyword)
        && declaration.AccessorList?.Accessors is [var first, var second]
        && first.IsKind(SyntaxKind.GetAccessorDeclaration)
        && second.Kind() is SyntaxKind.SetAccessorDeclaration or SyntaxKind.InitAccessorDeclaration
            ? (first, second)
            : null;

    // `F` in `get => F` or `get { return F; }`, `this.F` included.
    private static ExpressionSyntax? Returned(AccessorDeclarationSyntax getter) =>
        FieldName(getter switch
        {
            { ExpressionBody.Expression: var expression } => expression,
            { Body.Statements: [ReturnStatementSyntax { Expression: { } returned }] } => returned,
            _ => null,
        });

    // `F` in `set => F = value` or `set { F = value; }`.
    private static ExpressionSyntax? Assigned(AccessorDeclarationSyntax setter) =>
        (setter switch
        {
            { ExpressionBody.Expression: var expression } => expression,
            { Body.Statements: [ExpressionStatementSyntax { Expression: var statement }] } => statement,
            _ => null,
        }) is AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression, Right: IdentifierNameSyntax { Identifier.ValueText: ValueName } } assignment
            ? FieldName(assignment.Left)
            : null;

    private static ExpressionSyntax? FieldName(ExpressionSyntax? expression) =>
        expression switch
        {
            IdentifierNameSyntax name => name,
            MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } member => member.Name,
            _ => null,
        };

    private static bool IsPlainBackingField(IFieldSymbol field, IPropertySymbol property) =>
        field is { DeclaredAccessibility: Accessibility.Private, IsVolatile: false }
        && field.GetAttributes().IsEmpty
        && field.IsStatic == property.IsStatic
        && SymbolEqualityComparer.IncludeNullability.Equals(field.Type, property.Type);

    private static bool OnlyUsedIn(WalkContext ctx, IFieldSymbol field, AccessorDeclarationSyntax getter, AccessorDeclarationSyntax setter) =>
        MemberReferences.Of(field, ctx.Model.Compilation, ctx.Model)
            .All(reference => reference.Name.SyntaxTree == ctx.Tree
                && (getter.Span.Contains(reference.Name.Span) || setter.Span.Contains(reference.Name.Span)));
}
