// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;

namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// ASP.NET Core MVC controllers and actions, by qualified symbol (plan 29, D1). `TaintModel` keeps its own name-based
// test on purpose: for a taint source, wider is the safe side.
internal static class Controllers
{
    private const string ControllerBaseType = "Microsoft.AspNetCore.Mvc.ControllerBase";

    private const string ApiControllerType = "Microsoft.AspNetCore.Mvc.ApiControllerAttribute";

    private const string NonActionType = "Microsoft.AspNetCore.Mvc.NonActionAttribute";

    // `ControllerBase` is in the type's base chain.
    public static bool IsController(INamedTypeSymbol? type) =>
        type is { TypeKind: TypeKind.Class } && Symbols.Is(type, ControllerBaseType);

    // `[ApiController]` is on the type, on one of its base types, or on its assembly.
    public static bool IsApiController(INamedTypeSymbol? type)
    {
        if (type is null)
        {
            return false;
        }

        if (HasAttribute(type.ContainingAssembly?.GetAttributes() ?? [], ApiControllerType))
        {
            return true;
        }

        for (var current = type; current is not null; current = current.BaseType)
        {
            if (HasAttribute(current.GetAttributes(), ApiControllerType))
            {
                return true;
            }
        }

        return false;
    }

    // An ordinary public instance method of a controller, not an override and not `[NonAction]`.
    public static bool IsAction(IMethodSymbol method) =>
        method is { MethodKind: MethodKind.Ordinary, DeclaredAccessibility: Accessibility.Public, IsStatic: false, IsOverride: false }
        && !HasAttribute(method.GetAttributes(), NonActionType)
        && IsController(method.ContainingType);

    public static bool HasAttribute(IEnumerable<AttributeData> attributes, string qualifiedName) =>
        attributes.Any(attribute => attribute.AttributeClass is { } type && Symbols.QualifiedName(type) == qualifiedName);
}
