// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// no-rooted-action-route (plan 29, D2): a route template on a controller action that starts with `/` or `~/`, so it
// ignores the template its controller declares (its own or a base's). Endpoints and controllers without a template
// are not judged. Finding on the template; no replacement, the message asks to confirm the intent.
internal static class RootedActionRoutePattern
{
    private const string Rooted = "/";

    private const string AppRooted = "~/";

    public static void Apply(WalkContext ctx, string id)
    {
        foreach (var template in RouteTemplates.Of(ctx))
        {
            if (template is { Site: RouteTemplateSite.Method, Owner: IMethodSymbol method }
                && IsRooted(template.Value)
                && Controllers.IsAction(method)
                && RouteTemplates.HasTypeTemplate(method.ContainingType))
            {
                ctx.Report(id, template.Expression);
            }
        }
    }

    private static bool IsRooted(string value) =>
        value.StartsWith(Rooted, StringComparison.Ordinal) || value.StartsWith(AppRooted, StringComparison.Ordinal);
}
