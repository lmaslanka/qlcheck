using Microsoft.CodeAnalysis;
using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

// restrict-cors's hand-written shapes (plan 37) against the real Microsoft.AspNetCore.App reference pack: header values
// are `StringValues`, `Append` is an extension, `Origin` and the CORS headers are default interface members.
public sealed class CorsPackTests
{
    private const string Id = "restrict-cors";

    private const string CorsFile = """
        using System.Collections.Generic;
        using Microsoft.AspNetCore.Cors.Infrastructure;
        using Microsoft.AspNetCore.Http;
        using Microsoft.Extensions.Primitives;
        using Microsoft.Net.Http.Headers;

        namespace Shop;

        public static class CorsSetup
        {
            public static void Wildcard(HttpContext context)
            {
                context.Response.Headers.AccessControlAllowOrigin = "*";
            }

            public static void WildcardWithCredentials(HttpContext context)
            {
                context.Response.Headers.Append(HeaderNames.AccessControlAllowOrigin, "*");
                context.Response.Headers[HeaderNames.AccessControlAllowCredentials] = "true";
            }

            public static void Echo(HttpContext context)
            {
                var origin = context.Request.Headers.Origin;
                if (!StringValues.IsNullOrEmpty(origin))
                {
                    context.Response.Headers.AccessControlAllowOrigin = origin;
                    context.Response.Headers.AccessControlAllowCredentials = "true";
                }
            }

            public static void CheckedEcho(HttpContext context, HashSet<string> allowed)
            {
                var origin = context.Request.Headers.Origin.ToString();
                if (allowed.Contains(origin))
                {
                    context.Response.Headers.AccessControlAllowOrigin = origin;
                }
            }

            public static CorsPolicy AnyOrigin()
            {
                var policy = new CorsPolicy { SupportsCredentials = true };
                policy.Origins.Add("*");
                return policy;
            }

            public static CorsPolicy AnyCheck() => new CorsPolicy { IsOriginAllowed = _ => true };
        }
        """;

    [AspNetPackFact]
    public void The_hand_written_cors_shapes_match_the_real_reference_pack()
    {
        var findings = Run(new SourceFile("CorsSetup.cs", CorsFile), CorsPattern.Apply);

        Assert.Equal(
            [
                $"13 {MatchFixtures.Message}",
                $"18 {CorsPattern.WildcardCredentialsMessage}",
                $"27 {CorsPattern.CredentialsMessage}",
                $"44 {CorsPattern.PolicyThrowsMessage}",
                $"48 {MatchFixtures.Message}",
            ],
            findings.Select(finding => $"{finding.Line} {finding.Message}"));
    }

    private static List<Finding> Run(SourceFile file, Action<WalkContext, string> apply)
    {
        var tree = CSharpTrees.Parse(file);
        var compilation = CSharpCompilations.Create("Shop", [tree]).AddReferences(SharedFrameworks.AspNetCore());
        Assert.Empty(compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));
        var messages = new Dictionary<string, string>(StringComparer.Ordinal) { [Id] = MatchFixtures.Message };
        var ctx = WalkContext.Create(file, tree, compilation.GetSemanticModel(tree), messages, ProjectFacts.None);
        apply(ctx, Id);
        return ctx.Findings.OrderBy(finding => finding.Line).ToList();
    }
}
