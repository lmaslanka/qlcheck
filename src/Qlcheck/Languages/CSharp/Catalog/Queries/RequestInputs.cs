// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// The source types a compilation's requests bind (plan 29, D8), each with where it is first bound: the parameter types
// of controller actions (not `[FromServices]`/`[FromKeyedServices]`) and the `[FromBody]`/`[FromForm]`/`[FromQuery]`/
// `[AsParameters]` parameter types of minimal-API handlers; then, recursively, array and collection element types and
// the types of their properties. Only classes, structs and records declared in source count.
internal static class RequestInputs
{
    private const string EnumerableType = "System.Collections.Generic.IEnumerable`1";

    private static readonly HashSet<string> ServiceAttributes = new(StringComparer.Ordinal)
    {
        "Microsoft.AspNetCore.Mvc.FromServicesAttribute", "Microsoft.Extensions.DependencyInjection.FromKeyedServicesAttribute",
    };

    private static readonly HashSet<string> BindingAttributes = new(StringComparer.Ordinal)
    {
        "Microsoft.AspNetCore.Mvc.FromBodyAttribute", "Microsoft.AspNetCore.Mvc.FromFormAttribute", "Microsoft.AspNetCore.Mvc.FromQueryAttribute",
        "Microsoft.AspNetCore.Http.AsParametersAttribute",
    };

    public static Dictionary<INamedTypeSymbol, string> Of(Compilation compilation, IEnumerable<SyntaxTree> trees)
    {
        var inputs = new Dictionary<INamedTypeSymbol, string>(SymbolEqualityComparer.Default);
        foreach (var tree in trees)
        {
            var model = compilation.GetSemanticModel(tree);
            var nodes = tree.GetRoot().DescendantNodes().ToList();
            foreach (var (parameter, site) in Actions(model, nodes).Concat(Endpoints(model, nodes)))
            {
                Add(inputs, parameter.Type, site);
            }
        }

        return inputs;
    }

    private static IEnumerable<(IParameterSymbol Parameter, string Site)> Actions(SemanticModel model, List<SyntaxNode> nodes) =>
        nodes.OfType<MethodDeclarationSyntax>()
            .Select(declaration => model.GetDeclaredSymbol(declaration))
            .OfType<IMethodSymbol>()
            .Where(Controllers.IsAction)
            .SelectMany(method => method.Parameters
                .Where(parameter => !HasAny(parameter, ServiceAttributes))
                .Select(parameter => (parameter, $"`{method.ContainingType.Name}.{method.Name}`")));

    private static IEnumerable<(IParameterSymbol Parameter, string Site)> Endpoints(SemanticModel model, List<SyntaxNode> nodes) =>
        RouteTemplates.Of(model, [], nodes.OfType<InvocationExpressionSyntax>())
            .Where(template => template.Handler is not null)
            .SelectMany(template => Handler(model, template.Handler!)
                .Where(parameter => HasAny(parameter, BindingAttributes))
                .Select(parameter => (parameter, $"the `{template.Value}` endpoint")));

    private static IEnumerable<IParameterSymbol> Handler(SemanticModel model, ExpressionSyntax handler)
    {
        var info = model.GetSymbolInfo(handler);
        var method = info.Symbol as IMethodSymbol ?? info.CandidateSymbols.OfType<IMethodSymbol>().FirstOrDefault();
        return method?.Parameters ?? [];
    }

    private static bool HasAny(IParameterSymbol parameter, HashSet<string> attributes) =>
        parameter.GetAttributes().Any(attribute => attribute.AttributeClass is { } type && attributes.Contains(Symbols.QualifiedName(type)));

    // Adds a source type and, once, everything it binds in turn.
    private static void Add(Dictionary<INamedTypeSymbol, string> inputs, ITypeSymbol type, string site)
    {
        if (Element(type) is { } element)
        {
            Add(inputs, element, site);
            return;
        }

        if (Symbols.WithoutNullable(type) is not INamedTypeSymbol { TypeKind: TypeKind.Class or TypeKind.Struct } named
            || !named.Locations.Any(location => location.IsInSource)
            || !inputs.TryAdd(named.OriginalDefinition, site))
        {
            return;
        }

        foreach (var property in Properties(named))
        {
            Add(inputs, property.Type, site);
        }
    }

    // The element type of an array or a generic collection (not `string`).
    private static ITypeSymbol? Element(ITypeSymbol type) =>
        type switch
        {
            IArrayTypeSymbol array => array.ElementType,
            INamedTypeSymbol { SpecialType: SpecialType.None, IsGenericType: true } named => named.AllInterfaces.Prepend(named)
                .FirstOrDefault(candidate => Symbols.QualifiedName(candidate) == EnumerableType)?.TypeArguments[0],
            _ => null,
        };

    // The public instance properties of a type and of its source base types.
    public static IEnumerable<IPropertySymbol> Properties(INamedTypeSymbol type)
    {
        for (var current = type; current is not null && current.Locations.Any(location => location.IsInSource); current = current.BaseType)
        {
            foreach (var property in current.GetMembers().OfType<IPropertySymbol>())
            {
                if (property is { DeclaredAccessibility: Accessibility.Public, IsStatic: false, IsIndexer: false })
                {
                    yield return property;
                }
            }
        }
    }
}
