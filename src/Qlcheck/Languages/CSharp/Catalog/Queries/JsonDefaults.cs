// Copyright (c) qlcheck contributors.
using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// The binder a compilation's `JsonConvert.DefaultSettings` gives the calls that read with them (plan 43, D3, D4). Its
// source trees (generated ones excluded) assign the property, by symbol, outside any `if`, `?:`, `switch` or loop of
// the enclosing member (lambdas seen through, `StmtFacts.IsConditional`). An assignment is a lambda or anonymous method
// whose returned values are traced (`ValueTrace`) to settings created where their members (`ObjectSetup`) set an
// allow-list binder (`JsonBinders`) or none; anything else (a method group, a delegate from a field or parameter,
// settings from a call or a mutable field) cannot be judged. Computed once per compilation, as `CookiePolicy` is.
internal static class JsonDefaults
{
    private const string ConvertType = "Newtonsoft.Json.JsonConvert";

    private const string DefaultSettings = "DefaultSettings";

    private static readonly ConditionalWeakTable<Compilation, StrongBox<JsonDefaultBinder>> Cache = [];

    public static JsonDefaultBinder Binder(Compilation compilation) =>
        Cache.GetValue(compilation, key => new StrongBox<JsonDefaultBinder>(Compute(key))).Value;

    private static JsonDefaultBinder Compute(Compilation compilation) =>
        compilation.SyntaxTrees
            .Where(tree => !CookiePolicy.IsGenerated(tree))
            .SelectMany(tree =>
            {
                var model = new Lazy<SemanticModel>(() => compilation.GetSemanticModel(tree));
                return tree.GetRoot().DescendantNodes().OfType<AssignmentExpressionSyntax>()
                    .Where(assignment => IsDefaultSettings(model, assignment))
                    .Select(assignment => Judge(model.Value, assignment.Right));
            })
            .DefaultIfEmpty(JsonDefaultBinder.None)
            .Max();

    private static bool IsDefaultSettings(Lazy<SemanticModel> model, AssignmentExpressionSyntax assignment) =>
        assignment.IsKind(SyntaxKind.SimpleAssignmentExpression)
        && assignment.Left is IdentifierNameSyntax { Identifier.ValueText: DefaultSettings } or MemberAccessExpressionSyntax { Name.Identifier.ValueText: DefaultSettings }
        && !StmtFacts.IsConditional(assignment)
        && model.Value.GetSymbolInfo(assignment.Left).Symbol is IPropertySymbol { Name: DefaultSettings, ContainingType: var owner }
        && Symbols.QualifiedName(owner) == ConvertType;

    private static JsonDefaultBinder Judge(SemanticModel model, ExpressionSyntax value) =>
        Unwrap(value) switch
        {
            AnonymousFunctionExpressionSyntax function => Returned(function).Select(returned => JudgeReturned(model, returned)).DefaultIfEmpty(JsonDefaultBinder.Unknown).Max(),
            var other when model.GetConstantValue(other) is { HasValue: true, Value: null } => JsonDefaultBinder.None,
            _ => JsonDefaultBinder.Unknown,
        };

    // The settings a lambda returns: created with an allow-list binder or without, or not traced.
    private static JsonDefaultBinder JudgeReturned(SemanticModel model, ExpressionSyntax returned)
    {
        var origin = model.GetOperation(returned) is { } operation ? ValueTrace.Origin(model, operation, returned) : null;
        return origin switch
        {
            { ConstantValue: { HasValue: true, Value: null } } => JsonDefaultBinder.None,
            { Syntax: BaseObjectCreationExpressionSyntax creation } => JsonBinders.AnyAllowList(model, ObjectSetup.Members(model, creation)) ? JsonDefaultBinder.AllowList : JsonDefaultBinder.None,
            _ => JsonDefaultBinder.Unknown,
        };
    }

    // The values a lambda or anonymous method returns, not those of functions nested in it.
    private static IEnumerable<ExpressionSyntax> Returned(AnonymousFunctionExpressionSyntax function) =>
        function.ExpressionBody is { } body
            ? [body]
            : function.Block?.DescendantNodes()
                .OfType<ReturnStatementSyntax>()
                .Where(statement => ObjectSetup.Function(statement) == function)
                .Select(statement => statement.Expression)
                .OfType<ExpressionSyntax>() ?? [];

    private static ExpressionSyntax Unwrap(ExpressionSyntax expression) =>
        expression switch
        {
            ParenthesizedExpressionSyntax parenthesized => Unwrap(parenthesized.Expression),
            CastExpressionSyntax cast => Unwrap(cast.Expression),
            _ => expression,
        };
}
