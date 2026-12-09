// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// request-size-limit (plan 30): `[DisableRequestSizeLimit]`, and a constant `null` assigned (statement or initializer)
// to `MaxRequestBodySize` of `KestrelServerLimits`, `IHttpMaxRequestBodySizeFeature`, `IISServerOptions` or
// `HttpSysOptions`, by symbol. Any number is a limit, `long.MaxValue` included (no threshold). Test files and
// generated code are skipped (D1). Finding on the attribute or the assignment.
internal static class RequestSizeLimitPattern
{
    private const string DisableType = "Microsoft.AspNetCore.Mvc.DisableRequestSizeLimitAttribute";

    private const string LimitProperty = "MaxRequestBodySize";

    private static readonly HashSet<string> LimitOwners = new(StringComparer.Ordinal)
    {
        "Microsoft.AspNetCore.Server.Kestrel.Core.KestrelServerLimits", "Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature",
        "Microsoft.AspNetCore.Builder.IISServerOptions", "Microsoft.AspNetCore.Server.HttpSys.HttpSysOptions",
    };

    public static void Apply(WalkContext ctx, string id)
    {
        if (SecurityFiles.IsSkipped(ctx))
        {
            return;
        }

        foreach (var attribute in ctx.Nodes(SyntaxKind.Attribute).OfType<AttributeSyntax>())
        {
            if (ctx.Model.GetSymbolInfo(attribute).Symbol is IMethodSymbol { ContainingType: var type } && Symbols.QualifiedName(type) == DisableType)
            {
                ctx.Report(id, attribute);
            }
        }

        foreach (var assignment in ctx.Nodes(SyntaxKind.SimpleAssignmentExpression).OfType<AssignmentExpressionSyntax>())
        {
            if (ctx.Model.GetConstantValue(assignment.Right) is { HasValue: true, Value: null }
                && ctx.Model.GetSymbolInfo(assignment.Left).Symbol is IPropertySymbol { Name: LimitProperty, ContainingType: var owner }
                && LimitOwners.Contains(Symbols.QualifiedName(owner)))
            {
                ctx.Report(id, assignment);
            }
        }
    }
}
