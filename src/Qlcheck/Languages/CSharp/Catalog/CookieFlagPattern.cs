// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// cookie-httponly and cookie-secure (plan 30, D10, D11): one handler, parameterised by the flag. A parameterless
// `CookieOptions` creation (explicit or target-typed) whose `ObjectSetup.Members` never sets the flag, to any value,
// wherever it goes except to `IResponseCookies.Delete`; and a two-argument `IResponseCookies.Append(key, value)`, which
// sets neither flag. The copy constructor, `CookieBuilder` and other cookie types are not judged. Test files and
// generated code are skipped (D1). Nothing is reported where the compilation's global cookie policy enforces the flag
// (`CookiePolicy`, plan 37). Finding on the creation or the `Append` call.
internal static class CookieFlagPattern
{
    private const string OptionsType = "Microsoft.AspNetCore.Http.CookieOptions";

    private const string CookiesType = "Microsoft.AspNetCore.Http.IResponseCookies";

    private const string AppendMethod = "Append";

    private const string DeleteMethod = "Delete";

    private const int KeyAndValue = 2;

    public static void HttpOnly(WalkContext ctx, string id) => Apply(ctx, id, nameof(HttpOnly));

    public static void Secure(WalkContext ctx, string id) => Apply(ctx, id, nameof(Secure));

    private static void Apply(WalkContext ctx, string id, string flag)
    {
        if (SecurityFiles.IsSkipped(ctx))
        {
            return;
        }

        var creations = ctx.Nodes(SyntaxKind.ObjectCreationExpression).Concat(ctx.Nodes(SyntaxKind.ImplicitObjectCreationExpression))
            .OfType<BaseObjectCreationExpressionSyntax>()
            .Where(creation => IsFlaglessOptions(ctx.Model, creation, flag));
        var appends = ctx.Nodes(SyntaxKind.InvocationExpression).OfType<InvocationExpressionSyntax>()
            .Where(invocation => IsCookiesCall(ctx.Model, invocation, AppendMethod) && invocation.ArgumentList.Arguments.Count == KeyAndValue);
        var cookies = creations.Concat<SyntaxNode>(appends).OrderBy(node => node.SpanStart).ToList();
        if (cookies.Count == 0 || CookiePolicy.Enforces(ctx.Model.Compilation, flag))
        {
            return;
        }

        foreach (var node in cookies)
        {
            ctx.Report(id, node);
        }
    }

    private static bool IsFlaglessOptions(SemanticModel model, BaseObjectCreationExpressionSyntax creation, string flag) =>
        creation.ArgumentList is not { Arguments.Count: > 0 }
        && model.GetTypeInfo(creation).Type is { } type && Symbols.QualifiedName(type) == OptionsType
        && !IsDeleteArgument(model, creation)
        && !ObjectSetup.Members(model, creation).Any(member => member.Name == flag);

    private static bool IsDeleteArgument(SemanticModel model, BaseObjectCreationExpressionSyntax creation) =>
        creation.Parent is ArgumentSyntax { Parent.Parent: InvocationExpressionSyntax invocation } && IsCookiesCall(model, invocation, DeleteMethod);

    private static bool IsCookiesCall(SemanticModel model, InvocationExpressionSyntax invocation, string name) =>
        model.GetSymbolInfo(invocation).Symbol is IMethodSymbol { ContainingType: var type } method
        && method.Name == name
        && Symbols.Is(type, CookiesType);
}
