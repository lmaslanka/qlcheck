// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// Rows about the shape of a type's API as other code sees it (plan 12).
internal static class ApiDesignPatterns
{
    // Like Sonar's S4039: an unsealed type other assemblies can derive from implements a public interface method
    // explicitly and has no public or protected method of the same name, so a derived type that reimplements the
    // interface cannot call the base implementation.
    public static void InterfaceMethodCallable(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.MethodDeclaration))
        {
            var method = (MethodDeclarationSyntax)node;
            if (method.ExplicitInterfaceSpecifier is null
                || ctx.Model.GetDeclaredSymbol(method) is not { ExplicitInterfaceImplementations: [var implemented] } symbol
                || symbol.ContainingType is not { TypeKind: TypeKind.Class, IsSealed: false, IsStatic: false } type
                || !Symbols.IsVisibleOutsideAssembly(type)
                || !Symbols.IsVisibleOutsideAssembly(implemented.ContainingType)
                || HasCallableAlternative(type, implemented.Name))
            {
                continue;
            }

            ctx.Report(id, method.Identifier, $"Add a public or protected `{implemented.Name}` that derived types can call.");
        }
    }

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
