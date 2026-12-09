// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// Values written to a response header (plan 37, moved from restrictive-csp): on a
// `Microsoft.AspNetCore.Http.IHeaderDictionary` (by type), through the typed property, the indexer, or
// `Append`/`Add`/`TryAdd`, with the key a constant equal to the header's name (case ignored) or the
// `Microsoft.Net.Http.Headers.HeaderNames` field named as the property. Each write is the assignment or the call.
internal static class HeaderWrites
{
    private const string HeadersType = "Microsoft.AspNetCore.Http.IHeaderDictionary";

    private const string HeaderNamesType = "Microsoft.Net.Http.Headers.HeaderNames";

    private static readonly HashSet<string> AddMethods = new(StringComparer.Ordinal) { "Append", "Add", "TryAdd" };

    public static IEnumerable<(SyntaxNode Write, ExpressionSyntax Value)> Values(WalkContext ctx, string headerName, string propertyName)
    {
        foreach (var assignment in ctx.Nodes(SyntaxKind.SimpleAssignmentExpression).OfType<AssignmentExpressionSyntax>())
        {
            var isHeader = assignment.Left switch
            {
                ElementAccessExpressionSyntax { Expression: var headers, ArgumentList.Arguments: [var key] } => IsHeaders(ctx.Model, headers) && IsName(ctx.Model, key.Expression, headerName, propertyName),
                _ => IsProperty(ctx.Model, assignment.Left, propertyName),
            };
            if (isHeader)
            {
                yield return (assignment, assignment.Right);
            }
        }

        foreach (var invocation in ctx.Nodes(SyntaxKind.InvocationExpression).OfType<InvocationExpressionSyntax>())
        {
            if (invocation is { Expression: MemberAccessExpressionSyntax { Expression: var headers, Name.Identifier.ValueText: var method }, ArgumentList.Arguments: [var key, var value] }
                && AddMethods.Contains(method)
                && IsHeaders(ctx.Model, headers)
                && IsName(ctx.Model, key.Expression, headerName, propertyName))
            {
                yield return (invocation, value.Expression);
            }
        }
    }

    // A read of the header: its typed property, or the indexer with its name, on the header dictionary.
    public static bool IsRead(SemanticModel model, ExpressionSyntax expression, string headerName, string propertyName) =>
        expression is ElementAccessExpressionSyntax { Expression: var headers, ArgumentList.Arguments: [var key] }
            ? IsHeaders(model, headers) && IsName(model, key.Expression, headerName, propertyName)
            : expression is MemberAccessExpressionSyntax && IsProperty(model, expression, propertyName);

    // An expression typed as the ASP.NET Core header dictionary.
    public static bool IsHeaders(SemanticModel model, ExpressionSyntax expression) => Symbols.Is(model.GetTypeInfo(expression).Type, HeadersType);

    // The typed header property of that name on the header dictionary.
    public static bool IsProperty(SemanticModel model, ExpressionSyntax expression, string propertyName) =>
        model.GetSymbolInfo(expression).Symbol is IPropertySymbol { ContainingType: var owner } property
        && property.Name == propertyName
        && Symbols.Is(owner, HeadersType);

    // A key naming the header: a constant equal to its name, case ignored, or the `HeaderNames` field of the property's name.
    public static bool IsName(SemanticModel model, ExpressionSyntax key, string headerName, string propertyName) =>
        model.GetConstantValue(key).Value is string name
            ? name.Equals(headerName, StringComparison.OrdinalIgnoreCase)
            : model.GetSymbolInfo(key).Symbol is IFieldSymbol { ContainingType: var type } field && field.Name == propertyName && Symbols.QualifiedName(type) == HeaderNamesType;
}
