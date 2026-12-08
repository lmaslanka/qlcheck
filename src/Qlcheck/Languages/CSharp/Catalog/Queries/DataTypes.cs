// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// A data type (plan 25, D15): a record, or a class, struct or interface whose members, over all its partial
// declarations, are auto-properties, constructors, constants and nested types. One method, field, event, indexer,
// operator or property with an accessor body gives it behaviour. Base types are not looked at.
internal static class DataTypes
{
    public static bool IsData(INamedTypeSymbol type) =>
        type.IsRecord || type.GetMembers().All(member => member.IsImplicitlyDeclared || IsDataMember(member));

    private static bool IsDataMember(ISymbol member) =>
        member switch
        {
            IMethodSymbol method => method.MethodKind is MethodKind.Constructor or MethodKind.StaticConstructor
                or MethodKind.PropertyGet or MethodKind.PropertySet,
            IFieldSymbol field => field.IsConst,
            IPropertySymbol property => !property.IsIndexer && IsAutoProperty(property),
            INamedTypeSymbol => true,
            _ => false,
        };

    // Every declaration of the property has accessors without bodies and no expression body.
    public static bool IsAutoProperty(IPropertySymbol property) =>
        property.DeclaringSyntaxReferences.All(reference => reference.GetSyntax() is PropertyDeclarationSyntax { ExpressionBody: null, AccessorList: { } accessors }
            && accessors.Accessors.All(accessor => accessor.Body is null && accessor.ExpressionBody is null));
}
