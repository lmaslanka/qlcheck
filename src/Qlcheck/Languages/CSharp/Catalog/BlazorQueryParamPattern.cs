// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// blazor-query-param-type (plan 22): a `[SupplyParameterFromQuery]` property whose type, after taking an array's
// element type and unwrapping `Nullable<T>`, is not one Blazor's UrlValueConstraint parses: Blazor throws when the
// page receives it. DateOnly and TimeOnly are always allowed (D7); DateTimeOffset is not supported. Generated files
// are skipped (D15). Finding on the property type.
internal static class BlazorQueryParamPattern
{
    private const string SupplyFromQueryType = "Microsoft.AspNetCore.Components.SupplyParameterFromQueryAttribute";

    private static readonly SpecialType[] SpecialTypes =
    [
        SpecialType.System_String, SpecialType.System_Boolean, SpecialType.System_DateTime, SpecialType.System_Decimal,
        SpecialType.System_Double, SpecialType.System_Single, SpecialType.System_Int32, SpecialType.System_Int64,
    ];

    private static readonly string[] NamedTypes = ["System.Guid", "System.DateOnly", "System.TimeOnly"];

    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var node in ctx.Nodes(SyntaxKind.PropertyDeclaration))
        {
            var declaration = (PropertyDeclarationSyntax)node;
            if (ctx.Model.GetDeclaredSymbol(declaration) is { } property
                && property.GetAttributes().Any(attribute => Symbols.Is(attribute.AttributeClass, SupplyFromQueryType))
                && !Supported(property.Type))
            {
                ctx.Report(id, declaration.Type);
            }
        }
    }

    private static bool Supported(ITypeSymbol type)
    {
        var element = type is IArrayTypeSymbol array ? array.ElementType : type;
        if (element is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable)
        {
            element = nullable.TypeArguments[0];
        }

        return Array.IndexOf(SpecialTypes, element.SpecialType) >= 0
            || Array.Exists(NamedTypes, name => Symbols.QualifiedName(element) == name);
    }
}
