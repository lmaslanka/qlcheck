// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// attribute-usage (plan 22): a non-abstract attribute class with no `[AttributeUsage]` on it or on any base below
// `System.Attribute`, in source or metadata (D1; `System.Attribute` itself carries `AttributeTargets.All`, so the walk
// stops there). Abstract bases are exempt. An unsealed one also gets seal-attribute (D2). Generated files are
// skipped (D15). Finding on the class name.
internal static class AttributeUsagePattern
{
    private const string AttributeType = "System.Attribute";

    private const string AttributeUsageType = "System.AttributeUsageAttribute";

    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var node in ctx.Nodes(SyntaxKind.ClassDeclaration))
        {
            var type = (ClassDeclarationSyntax)node;
            if (ctx.Model.GetDeclaredSymbol(type) is { IsAbstract: false } symbol && LacksUsage(symbol))
            {
                ctx.Report(id, type.Identifier);
            }
        }
    }

    // The class reaches System.Attribute with no `[AttributeUsage]` on the way.
    private static bool LacksUsage(INamedTypeSymbol symbol)
    {
        for (var current = symbol; current is not null; current = current.BaseType)
        {
            if (Symbols.QualifiedName(current) == AttributeType)
            {
                return true;
            }

            if (current.GetAttributes().Any(attribute => Symbols.Is(attribute.AttributeClass, AttributeUsageType)))
            {
                return false;
            }
        }

        return false;
    }
}
