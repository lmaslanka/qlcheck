// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// A CORS policy open to every origin (plan 34, design 6), by symbol on CorsPolicyBuilder: AllowAnyOrigin(),
// WithOrigins or the constructor with "*" as the only origin, and SetIsOriginAllowed with an always-true check.
// With AllowCredentials() on the same builder the message says what goes wrong: the first two throw when the policy
// is built, the third lets any website act as the signed-in user. Headers written by hand: `CorsHeaderWrites`; a
// `CorsPolicy` built by hand: `CorsPolicyObjects` (plan 37).
internal static class CorsPattern
{
    private const string BuilderType = "Microsoft.AspNetCore.Cors.Infrastructure.CorsPolicyBuilder";

    private const string AllowAnyOriginMethod = "AllowAnyOrigin";

    private const string WithOriginsMethod = "WithOrigins";

    private const string SetIsOriginAllowedMethod = "SetIsOriginAllowed";

    private const string AllowCredentialsMethod = "AllowCredentials";

    private const string AnyOrigin = "*";

    private const string ThrowsMessage = "This CORS policy allows any origin and also `AllowCredentials()`, which ASP.NET Core rejects with an `InvalidOperationException` when the policy is built. List the trusted origins with `WithOrigins(...)`.";

    internal const string CredentialsMessage = "This CORS policy accepts every origin with credentials: any website can send requests with the user's cookies and read the responses. List the trusted origins with `WithOrigins(...)`, or echo the request's `Origin` only when it is on that list.";

    internal const string PolicyThrowsMessage = "This `CorsPolicy` allows any origin and also sets `SupportsCredentials`, which ASP.NET Core rejects: every CORS request it evaluates fails with an `ArgumentException`. List the trusted origins in `Origins`.";

    internal const string WildcardCredentialsMessage = "This response allows any origin (`Access-Control-Allow-Origin: *`) and also sends `Access-Control-Allow-Credentials: true`. Browsers refuse that pair, so every request that sends cookies fails. Echo the request's `Origin` only when it is on a list of trusted origins, or use the CORS middleware with `WithOrigins(...)`.";

    public static void Apply(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.InvocationExpression))
        {
            ReportCall(ctx, id, (InvocationExpressionSyntax)node);
        }

        foreach (var node in ctx.Nodes(SyntaxKind.ObjectCreationExpression).Concat(ctx.Nodes(SyntaxKind.ImplicitObjectCreationExpression)))
        {
            if (Symbols.Is(Symbols.TypeOf(ctx, node), BuilderType)
                && node is BaseObjectCreationExpressionSyntax { ArgumentList.Arguments: var arguments }
                && OnlyAnyOrigin(ctx, arguments))
            {
                Report(ctx, id, node, ThrowsMessage);
            }
        }

        CorsHeaderWrites.Apply(ctx, id);
        CorsPolicyObjects.Apply(ctx, id);
    }

    private static void ReportCall(WalkContext ctx, string id, InvocationExpressionSyntax invocation)
    {
        if (Symbols.SymbolOf(ctx, invocation) is not IMethodSymbol method || !Symbols.Is(method.ContainingType, BuilderType))
        {
            return;
        }

        var arguments = invocation.ArgumentList.Arguments;
        if (method.Name == SetIsOriginAllowedMethod && AlwaysTrue(ctx, arguments))
        {
            Report(ctx, id, invocation, CredentialsMessage);
            return;
        }

        if (OpensToAnyOrigin(ctx, method.Name, arguments))
        {
            Report(ctx, id, invocation, ThrowsMessage);
        }
    }

    private static bool OpensToAnyOrigin(WalkContext ctx, string method, SeparatedSyntaxList<ArgumentSyntax> arguments) =>
        method == AllowAnyOriginMethod || (method == WithOriginsMethod && OnlyAnyOrigin(ctx, arguments));

    private static void Report(WalkContext ctx, string id, SyntaxNode node, string credentialsMessage)
    {
        if (UsesCredentials(ctx, node))
        {
            ctx.ReportCustom(id, node, credentialsMessage);
            return;
        }

        ctx.Report(id, node);
    }

    // "*" is the only origin: one constant argument, or one array or collection expression of one constant.
    // "*" among other origins allows nothing extra.
    private static bool OnlyAnyOrigin(WalkContext ctx, SeparatedSyntaxList<ArgumentSyntax> arguments)
    {
        if (arguments is not [var argument])
        {
            return false;
        }

        var elements = argument.Expression switch
        {
            ImplicitArrayCreationExpressionSyntax implicitArray => implicitArray.Initializer.Expressions.ToList(),
            ArrayCreationExpressionSyntax { Initializer: { } initializer } => initializer.Expressions.ToList(),
            CollectionExpressionSyntax collection => collection.Elements.OfType<ExpressionElementSyntax>().Select(element => element.Expression).ToList(),
            var single => [single],
        };
        return elements is [var only] && ctx.Model.GetConstantValue(only) is { HasValue: true, Value: AnyOrigin };
    }

    // A lambda or anonymous method whose result is the constant `true`.
    private static bool AlwaysTrue(WalkContext ctx, SeparatedSyntaxList<ArgumentSyntax> arguments) =>
        arguments is [var argument] && AlwaysTrue(ctx.Model, argument.Expression);

    internal static bool AlwaysTrue(SemanticModel model, ExpressionSyntax function)
    {
        var result = function switch
        {
            AnonymousFunctionExpressionSyntax { ExpressionBody: { } body } => body,
            AnonymousFunctionExpressionSyntax { Block.Statements: [ReturnStatementSyntax { Expression: { } returned }] } => returned,
            _ => null,
        };
        return result is not null && model.GetConstantValue(result) is { HasValue: true, Value: true };
    }

    // AllowCredentials() in the same fluent chain, or on the same local or parameter in the same function body.
    private static bool UsesCredentials(WalkContext ctx, SyntaxNode node)
    {
        var (names, root) = Chain(node);
        if (names.Contains(AllowCredentialsMethod))
        {
            return true;
        }

        if (ctx.Model.GetSymbolInfo(root).Symbol is not (ILocalSymbol or IParameterSymbol) || Body(node) is not { } body)
        {
            return false;
        }

        var builder = ctx.Model.GetSymbolInfo(root).Symbol;
        return body.DescendantNodes().OfType<InvocationExpressionSyntax>().Any(invocation =>
            Chain(invocation) is var (others, otherRoot)
            && others.Contains(AllowCredentialsMethod)
            && SymbolEqualityComparer.Default.Equals(ctx.Model.GetSymbolInfo(otherRoot).Symbol, builder));
    }

    // The method names of the fluent chain the node belongs to, and the expression the chain starts from.
    private static (HashSet<string> Names, ExpressionSyntax Root) Chain(SyntaxNode node)
    {
        var top = node;
        while (top.Parent is MemberAccessExpressionSyntax { Parent: InvocationExpressionSyntax outer })
        {
            top = outer;
        }

        var names = new HashSet<string>(StringComparer.Ordinal);
        var current = (ExpressionSyntax)top;
        while (current is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax member })
        {
            names.Add(member.Name.Identifier.Text);
            current = member.Expression;
        }

        return (names, current);
    }

    private static SyntaxNode? Body(SyntaxNode node) =>
        node.Ancestors().FirstOrDefault(ancestor => ancestor is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax or BaseMethodDeclarationSyntax or AccessorDeclarationSyntax);
}
