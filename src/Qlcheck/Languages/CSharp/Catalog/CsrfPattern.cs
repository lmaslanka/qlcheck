// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// csrf-enabled (plan 30): antiforgery validation turned off, by symbol: an `[IgnoreAntiforgeryToken]` attribute, a
// creation of that type or the type as a generic argument (`Filters.Add<...>()`), a
// `RoutingEndpointConventionBuilderExtensions.DisableAntiforgery` call, and `[RequireAntiforgeryToken(false)]`. Test
// files and generated code are skipped (D1). A judgment call: the message asks the agent to ask the user.
internal static class CsrfPattern
{
    private const string IgnoreType = "Microsoft.AspNetCore.Mvc.IgnoreAntiforgeryTokenAttribute";

    private const string RequireType = "Microsoft.AspNetCore.Antiforgery.RequireAntiforgeryTokenAttribute";

    private const string ConventionType = "Microsoft.AspNetCore.Builder.RoutingEndpointConventionBuilderExtensions";

    private const string DisableMethod = "DisableAntiforgery";

    public static void Apply(WalkContext ctx, string id)
    {
        if (SecurityFiles.IsSkipped(ctx))
        {
            return;
        }

        foreach (var node in Disabling(ctx))
        {
            ctx.Report(id, node);
        }
    }

    // The attributes, creations, type arguments and `DisableAntiforgery` names that turn antiforgery off.
    private static IEnumerable<SyntaxNode> Disabling(WalkContext ctx)
    {
        var attributes = ctx.Nodes(SyntaxKind.Attribute).OfType<AttributeSyntax>()
            .Where(attribute => IsIgnore(ctx.Model, attribute) || IsRequireFalse(ctx.Model, attribute));
        var creations = ctx.Nodes(SyntaxKind.ObjectCreationExpression).Concat(ctx.Nodes(SyntaxKind.ImplicitObjectCreationExpression))
            .Where(creation => Is(ctx.Model.GetTypeInfo(creation).Type, IgnoreType));
        var typeArguments = ctx.Nodes(SyntaxKind.TypeArgumentList).OfType<TypeArgumentListSyntax>()
            .SelectMany(list => list.Arguments)
            .Where(argument => Is(ctx.Model.GetTypeInfo(argument).Type, IgnoreType));
        var calls = ctx.Nodes(SyntaxKind.InvocationExpression).OfType<InvocationExpressionSyntax>()
            .Select(invocation => DisableName(ctx.Model, invocation))
            .OfType<SyntaxNode>();
        return attributes.Concat<SyntaxNode>(creations).Concat(typeArguments).Concat(calls).OrderBy(node => node.SpanStart);
    }

    private static SimpleNameSyntax? DisableName(SemanticModel model, InvocationExpressionSyntax invocation) =>
        invocation.Expression is MemberAccessExpressionSyntax { Name: { Identifier.ValueText: DisableMethod } name }
        && model.GetSymbolInfo(invocation).Symbol is IMethodSymbol method
        && Is(method.ContainingType, ConventionType)
            ? name
            : null;

    private static bool IsIgnore(SemanticModel model, AttributeSyntax attribute) =>
        model.GetSymbolInfo(attribute).Symbol is IMethodSymbol { ContainingType: var type } && Is(type, IgnoreType);

    private static bool IsRequireFalse(SemanticModel model, AttributeSyntax attribute) =>
        model.GetSymbolInfo(attribute).Symbol is IMethodSymbol { ContainingType: var type }
        && Is(type, RequireType)
        && attribute.ArgumentList?.Arguments is [var argument, ..]
        && model.GetConstantValue(argument.Expression).Value is false;

    private static bool Is(ITypeSymbol? type, string qualifiedName) => type is not null && Symbols.QualifiedName(type) == qualifiedName;
}
