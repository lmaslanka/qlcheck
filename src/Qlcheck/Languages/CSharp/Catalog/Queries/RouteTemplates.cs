// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// The route template literals of a file (plan 29): the `template` constructor argument, or the `Route` named argument
// (`[AcceptVerbs]`), of an attribute implementing `IRouteTemplateProvider` on a type or a method; and the `pattern`
// argument of a `Map*` method declared in `Microsoft.AspNetCore.Builder` (`prefix` for `MapGroup`), with its `handler`.
// Only arguments with a constant string value count.
internal static class RouteTemplates
{
    private const string ProviderType = "Microsoft.AspNetCore.Mvc.Routing.IRouteTemplateProvider";

    private const string BuilderNamespace = "Microsoft.AspNetCore.Builder";

    private const string MapPrefix = "Map";

    private const string GroupMethod = "MapGroup";

    private const string TemplateParameter = "template";

    private const string RouteProperty = "Route";

    private const string PatternParameter = "pattern";

    private const string PrefixParameter = "prefix";

    private const string HandlerParameter = "handler";

    public static IEnumerable<RouteTemplate> Of(WalkContext ctx) =>
        Of(ctx.Model, ctx.Nodes(SyntaxKind.Attribute).OfType<AttributeSyntax>(), ctx.Nodes(SyntaxKind.InvocationExpression).OfType<InvocationExpressionSyntax>());

    public static IEnumerable<RouteTemplate> Of(SemanticModel model, IEnumerable<AttributeSyntax> attributes, IEnumerable<InvocationExpressionSyntax> invocations) =>
        attributes.Select(attribute => FromAttribute(model, attribute))
            .Concat(invocations.Select(invocation => FromEndpoint(model, invocation)))
            .OfType<RouteTemplate>()
            .OrderBy(template => template.Expression.SpanStart);

    // The type, or a base type (route attributes are `Inherited = true`), has a route attribute with a non-empty
    // template.
    public static bool HasTypeTemplate(INamedTypeSymbol type)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (current.GetAttributes().Any(HasTemplate))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasTemplate(AttributeData attribute)
    {
        if (attribute is not { AttributeClass: { } type, AttributeConstructor: { } constructor } || !Symbols.Is(type, ProviderType))
        {
            return false;
        }

        var positional = constructor.Parameters
            .Select((parameter, index) => (parameter.Name, Value: index < attribute.ConstructorArguments.Length ? attribute.ConstructorArguments[index].Value : null));
        var named = attribute.NamedArguments.Select(argument => (Name: argument.Key == RouteProperty ? TemplateParameter : argument.Key, argument.Value.Value));
        return positional.Concat(named).Any(argument => argument.Name == TemplateParameter && argument.Value is string { Length: > 0 });
    }

    private static RouteTemplate? FromAttribute(SemanticModel model, AttributeSyntax attribute)
    {
        if (model.GetSymbolInfo(attribute).Symbol is not IMethodSymbol constructor
            || !Symbols.Is(constructor.ContainingType, ProviderType)
            || Site(model, attribute) is not var (site, owner))
        {
            return null;
        }

        return TemplateArgument(attribute, constructor) is { } expression && model.GetConstantValue(expression).Value is string value
            ? new RouteTemplate(expression, value, site, owner, Handler: null)
            : null;
    }

    private static (RouteTemplateSite Site, ISymbol Owner)? Site(SemanticModel model, AttributeSyntax attribute)
    {
        var target = attribute.Parent?.Parent;
        return target switch
        {
            BaseTypeDeclarationSyntax type when model.GetDeclaredSymbol(type) is { } symbol => (RouteTemplateSite.Type, symbol),
            MethodDeclarationSyntax method when model.GetDeclaredSymbol(method) is { } symbol => (RouteTemplateSite.Method, symbol),
            _ => null,
        };
    }

    private static ExpressionSyntax? TemplateArgument(AttributeSyntax attribute, IMethodSymbol constructor)
    {
        var arguments = attribute.ArgumentList?.Arguments ?? default;
        for (var index = 0; index < arguments.Count; index++)
        {
            var argument = arguments[index];
            var name = argument switch
            {
                { NameEquals: { } equals } => equals.Name.Identifier.ValueText == RouteProperty ? TemplateParameter : null,
                { NameColon: { } colon } => colon.Name.Identifier.ValueText,
                _ => index < constructor.Parameters.Length ? constructor.Parameters[index].Name : null,
            };
            if (name == TemplateParameter)
            {
                return argument.Expression;
            }
        }

        return null;
    }

    private static RouteTemplate? FromEndpoint(SemanticModel model, InvocationExpressionSyntax invocation)
    {
        if (model.GetOperation(invocation) is not IInvocationOperation { TargetMethod: var method } operation
            || !method.Name.StartsWith(MapPrefix, StringComparison.Ordinal)
            || method.ContainingType?.ContainingNamespace?.ToDisplayString() != BuilderNamespace)
        {
            return null;
        }

        var patternName = method.Name == GroupMethod ? PrefixParameter : PatternParameter;
        if (Argument(operation, patternName) is not { } expression || model.GetConstantValue(expression).Value is not string value)
        {
            return null;
        }

        return new RouteTemplate(expression, value, RouteTemplateSite.Endpoint, Owner: null, Argument(operation, HandlerParameter));
    }

    private static ExpressionSyntax? Argument(IInvocationOperation operation, string parameter) =>
        operation.Arguments
            .Where(argument => argument.Parameter?.Name == parameter)
            .Select(argument => argument.Syntax)
            .OfType<ArgumentSyntax>()
            .Select(argument => argument.Expression)
            .FirstOrDefault();
}
