// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// model-binding (plan 29, narrowed): `X.Query[key]` or `X.Form[key]` where the property is `HttpRequest`'s, the key
// has a constant string value, and the innermost enclosing method (lambdas are looked through; local functions and
// accessors are not) is a controller action. Finding on the element access.
internal static class ModelBindingPattern
{
    private const string RequestType = "Microsoft.AspNetCore.Http.HttpRequest";

    private static readonly HashSet<string> Collections = new(StringComparer.Ordinal) { "Query", "Form" };

    public static void Apply(WalkContext ctx, string id)
    {
        foreach (var access in ctx.Nodes(SyntaxKind.ElementAccessExpression).OfType<ElementAccessExpressionSyntax>())
        {
            if (IsConstantKeyRead(ctx.Model, access) && InAction(ctx.Model, access))
            {
                ctx.Report(id, access);
            }
        }
    }

    // `Query[key]` or `Form[key]` of an `HttpRequest`, with a constant key.
    private static bool IsConstantKeyRead(SemanticModel model, ElementAccessExpressionSyntax access) =>
        access is { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: var name } member, ArgumentList.Arguments: [var key] }
        && Collections.Contains(name)
        && model.GetConstantValue(key.Expression).Value is string
        && model.GetSymbolInfo(member).Symbol is IPropertySymbol { ContainingType: var owner } && Symbols.QualifiedName(owner) == RequestType;

    private static bool InAction(SemanticModel model, SyntaxNode node) =>
        node.Ancestors().FirstOrDefault(ancestor => ancestor is BaseMethodDeclarationSyntax or LocalFunctionStatementSyntax or AccessorDeclarationSyntax) is MethodDeclarationSyntax declaration
        && model.GetDeclaredSymbol(declaration) is { } method
        && Controllers.IsAction(method);
}
