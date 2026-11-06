// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// Rows about the shape of a type's API as other code sees it (plan 12).
internal static class ApiDesignPatterns
{
    private const string CollectionName = "System.Collections.Generic.ICollection`1";

    private const string ReadOnlyPrefix = "ReadOnly";

    private static readonly string[] ImmutableNamespaces = ["System.Collections.Immutable", "System.Collections.Frozen"];

    // Like Sonar's S4039: an unsealed type other assemblies can derive from implements a public interface method
    // explicitly and has no public or protected method of the same name, so a derived type that reimplements the
    // interface cannot call the base implementation.
    public static void InterfaceMethodCallable(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.MethodDeclaration))
        {
            var method = (MethodDeclarationSyntax)node;
            if (method.ExplicitInterfaceSpecifier is not null
                && ctx.Model.GetDeclaredSymbol(method) is { ExplicitInterfaceImplementations: [var implemented] } symbol
                && HidesFromDerived(symbol.ContainingType, implemented))
            {
                ctx.Report(id, method.Identifier, $"Add a public or protected `{implemented.Name}` that derived types can call.");
            }
        }
    }

    // An unsealed class other assemblies can derive from, implementing a visible interface's method with no public
    // or protected method of the same name.
    private static bool HidesFromDerived(INamedTypeSymbol type, IMethodSymbol implemented) =>
        type is { TypeKind: TypeKind.Class, IsSealed: false, IsStatic: false }
        && Symbols.IsVisibleOutsideAssembly(type)
        && Symbols.IsVisibleOutsideAssembly(implemented.ContainingType)
        && !HasCallableAlternative(type, implemented.Name);

    // Like Sonar's S4226: an extension method on a class or struct declared in this source, in the same namespace as
    // the extension. The method can be a member of the type instead. Interfaces and enums cannot take it as a member.
    public static void ExtensionOwnNamespace(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.MethodDeclaration))
        {
            if (ctx.Model.GetDeclaredSymbol(node) is not IMethodSymbol { IsExtensionMethod: true, Parameters: [var receiver, ..] } method
                || receiver.Type.OriginalDefinition is not INamedTypeSymbol { TypeKind: TypeKind.Class or TypeKind.Struct } type
                || !type.Locations.Any(location => location.IsInSource)
                || !SymbolEqualityComparer.Default.Equals(type.ContainingNamespace, method.ContainingNamespace))
            {
                continue;
            }

            ctx.Report(id, ((MethodDeclarationSyntax)node).Identifier, $"Make it a member of `{type.Name}`, or move it to another namespace.");
        }
    }

    // Like Sonar's S2386: a `static readonly` field other assemblies can see whose array or collection is still
    // mutable, so `readonly` protects only the reference. A plain `public static` field is no-public-static-field's.
    public static void PublicStaticMutable(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.FieldDeclaration))
        {
            var field = (FieldDeclarationSyntax)node;
            if (!field.Modifiers.Any(SyntaxKind.StaticKeyword)
                || !field.Modifiers.Any(SyntaxKind.ReadOnlyKeyword)
                || !Symbols.IsVisibleOutsideAssembly(ctx, field)
                || !IsMutableCollection(ctx.Model.GetTypeInfo(field.Declaration.Type).Type))
            {
                continue;
            }

            foreach (var variable in field.Declaration.Variables)
            {
                ctx.Report(id, variable.Identifier, "Expose a read-only or immutable collection instead.");
            }
        }
    }

    private static bool IsMutableCollection(ITypeSymbol? type) =>
        type is IArrayTypeSymbol
        || (type is not null
            && Symbols.Is(type, CollectionName)
            && !type.Name.StartsWith(ReadOnlyPrefix, StringComparison.Ordinal)
            && !ImmutableNamespaces.Contains(type.ContainingNamespace?.ToDisplayString(), StringComparer.Ordinal));

    private static bool HasCallableAlternative(INamedTypeSymbol type, string name)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (current.GetMembers(name).OfType<IMethodSymbol>().Any(member =>
                    member.ExplicitInterfaceImplementations.IsEmpty
                    && member.DeclaredAccessibility is Accessibility.Public or Accessibility.Protected or Accessibility.ProtectedOrInternal))
            {
                return true;
            }
        }

        return false;
    }
}
