// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// http-verb-attribute (plan 29): an action (`Controllers.IsAction`) of an `[ApiController]` type with no attribute
// implementing `IActionHttpMethodProvider` (`[HttpGet]`...`[AcceptVerbs]`); `[Route]` alone does not choose a verb.
// Finding on the method name.
internal static class HttpVerbAttributePattern
{
    private const string VerbProviderType = "Microsoft.AspNetCore.Mvc.Routing.IActionHttpMethodProvider";

    public static void Apply(WalkContext ctx, string id)
    {
        foreach (var declaration in ctx.Nodes(SyntaxKind.MethodDeclaration).OfType<MethodDeclarationSyntax>())
        {
            if (ctx.Model.GetDeclaredSymbol(declaration) is { } method
                && Controllers.IsAction(method)
                && Controllers.IsApiController(method.ContainingType)
                && !method.GetAttributes().Any(attribute => Symbols.Is(attribute.AttributeClass, VerbProviderType)))
            {
                ctx.Report(id, declaration.Identifier);
            }
        }
    }
}
