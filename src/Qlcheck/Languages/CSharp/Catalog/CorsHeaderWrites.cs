// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// restrict-cors written by hand (plan 37, D4, D6): an `Access-Control-Allow-Origin` header set on an
// `IHeaderDictionary` (`HeaderWrites`) to the constant "*". When the same function body also sets
// `Access-Control-Allow-Credentials` to the constant "true" (case ignored), browsers refuse the pair, so the Finding
// says the credentialed calls break. Finding on the value.
internal static class CorsHeaderWrites
{
    private const string OriginHeader = "Access-Control-Allow-Origin";

    private const string OriginProperty = "AccessControlAllowOrigin";

    private const string CredentialsHeader = "Access-Control-Allow-Credentials";

    private const string CredentialsProperty = "AccessControlAllowCredentials";

    private const string AnyOrigin = "*";

    private const string True = "true";

    public static void Apply(WalkContext ctx, string id)
    {
        var withCredentials = HeaderWrites.Values(ctx, CredentialsHeader, CredentialsProperty)
            .Where(write => ctx.Model.GetConstantValue(write.Value).Value is string value && value.Equals(True, StringComparison.OrdinalIgnoreCase))
            .Select(write => ObjectSetup.Function(write.Write))
            .ToHashSet();
        foreach (var (write, value) in HeaderWrites.Values(ctx, OriginHeader, OriginProperty))
        {
            if (ctx.Model.GetConstantValue(value) is not { HasValue: true, Value: AnyOrigin })
            {
                continue;
            }

            if (withCredentials.Contains(ObjectSetup.Function(write)))
            {
                ctx.ReportCustom(id, value, CorsPattern.WildcardCredentialsMessage);
                continue;
            }

            ctx.Report(id, value);
        }
    }
}
