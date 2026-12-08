// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// js-invokable-public (plan 22): a `[JSInvokable]` method Blazor's DotNetDispatcher cannot find (D6). It looks up
// public instance methods, public static methods of exported (public all the way out) types, and skips generic
// methods; an explicit interface implementation is private. The detail names which. Generated files are skipped
// (D15). Finding on the method name.
internal static class JsInvokablePattern
{
    private const string JsInvokableType = "Microsoft.JSInterop.JSInvokableAttribute";

    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var node in ctx.Nodes(SyntaxKind.MethodDeclaration))
        {
            var declaration = (MethodDeclarationSyntax)node;
            if (ctx.Model.GetDeclaredSymbol(declaration) is { } method
                && method.GetAttributes().Any(attribute => Symbols.Is(attribute.AttributeClass, JsInvokableType))
                && Unreachable(method) is { } reason)
            {
                ctx.Report(id, declaration.Identifier, $"`{declaration.Identifier.ValueText}` {reason}.");
            }
        }
    }

    private static string? Unreachable(IMethodSymbol method)
    {
        if (!method.ExplicitInterfaceImplementations.IsEmpty)
        {
            return "is an explicit interface implementation";
        }

        if (method.DeclaredAccessibility != Accessibility.Public)
        {
            return $"is {SyntaxFacts.GetText(method.DeclaredAccessibility)}";
        }

        if (method.IsGenericMethod)
        {
            return "is generic";
        }

        return method.IsStatic && NotExported(method.ContainingType) is { } type ? $"is static and `{type.Name}` is not public" : null;
    }

    // The innermost type on the way out that is not public, or null when the type is exported.
    private static INamedTypeSymbol? NotExported(INamedTypeSymbol? type)
    {
        for (var current = type; current is not null; current = current.ContainingType)
        {
            if (current.DeclaredAccessibility != Accessibility.Public)
            {
                return current;
            }
        }

        return null;
    }
}
