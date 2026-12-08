// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Qlcheck.Languages.CSharp.Catalog;

// no-array-for-params (plan 25, D10): an argument passed in normal form (`ArgumentKind.Explicit`) to a `params`
// parameter whose expression is an array creation with an initializer, an empty array (`new T[0]`, `new T[] { }`) or a
// collection expression. Skipped: a spread (no expanded form), a computed size (`new T[n]`), and a single element
// that is `null`, `default`, has no type or converts to the parameter type (written alone it would be the array
// itself). Generated files and files with compile errors are skipped. Finding on the array; replacement the elements
// joined with `, ` for an unnamed argument; an empty array gets a detail and no replacement.
internal static class ArrayForParamsPattern
{
    private const string Empty = "It is empty: omit it.";

    private const string Separator = ", ";

    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        var hasErrors = new Lazy<bool>(() => ctx.Model.GetDiagnostics().Any(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));
        foreach (var node in ctx.Nodes(SyntaxKind.Argument))
        {
            var argument = (ArgumentSyntax)node;
            if (ctx.Model.GetOperation(argument) is not IArgumentOperation { ArgumentKind: ArgumentKind.Explicit, Parameter: { IsParams: true } parameter }
                || Elements(argument.Expression) is not { } elements
                || IsLoneArray(ctx.Model, elements, parameter.Type)
                || hasErrors.Value)
            {
                continue;
            }

            if (elements.Count == 0)
            {
                ctx.Report(id, argument.Expression, Empty);
            }
            else
            {
                ctx.ReportWith(id, argument.Expression, argument.NameColon is null ? string.Join(Separator, elements.Select(element => element.WithoutTrivia())) : null);
            }
        }
    }

    // The written elements of an array or collection the compiler could build itself, or null.
    private static IReadOnlyList<ExpressionSyntax>? Elements(ExpressionSyntax expression) =>
        expression switch
        {
            ArrayCreationExpressionSyntax { Initializer: { } initializer } => initializer.Expressions,
            ArrayCreationExpressionSyntax { Type.RankSpecifiers: [{ Sizes: [LiteralExpressionSyntax { Token.ValueText: "0" }] }] } => [],
            ImplicitArrayCreationExpressionSyntax implicitArray => implicitArray.Initializer.Expressions,
            CollectionExpressionSyntax collection when collection.Elements.All(element => element is ExpressionElementSyntax) =>
                collection.Elements.Cast<ExpressionElementSyntax>().Select(element => element.Expression).ToList(),
            _ => null,
        };

    private static bool IsLoneArray(SemanticModel model, IReadOnlyList<ExpressionSyntax> elements, ITypeSymbol parameterType) =>
        elements is [var lone]
        && (lone.Kind() is SyntaxKind.NullLiteralExpression or SyntaxKind.DefaultLiteralExpression
            || model.GetTypeInfo(lone).Type is not { } type
            || model.Compilation.ClassifyConversion(type, parameterType).IsImplicit);
}
