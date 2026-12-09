using Microsoft.CodeAnalysis;
using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

// The shapes of plan 37 against the real Microsoft.AspNetCore.App reference pack: restrict-cors's hand-written headers
// (values are `StringValues`, `Append` is an extension, `Origin` and the CORS headers are default interface members)
// and `CorsPolicy`, an echo behind a validator handed the `HttpContext` (plan 43, D1), and the global cookie policy the
// cookie rows read.
public sealed class SecurityPackTests
{
    private const string Cors = "restrict-cors";

    private const string CookieHttpOnly = "cookie-httponly";

    private const string CookieSecure = "cookie-secure";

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

            public static async System.Threading.Tasks.Task ValidatedEcho(HttpContext context, RequestDelegate next, OriginList origins)
            {
                if (!origins.IsAllowed(context))
                {
                    await next(context);
                    return;
                }

                context.Response.Headers.AccessControlAllowOrigin = context.Request.Headers.Origin;
                context.Response.Headers.AccessControlAllowCredentials = "true";
                await next(context);
            }
        }

        public sealed class OriginList(HashSet<string> allowed)
        {
            public bool IsAllowed(HttpContext context) => allowed.Contains(context.Request.Headers.Origin.ToString());
        }
        """;

    private const string ProgramFile = """
        using Microsoft.AspNetCore.Builder;
        using Microsoft.AspNetCore.CookiePolicy;
        using Microsoft.AspNetCore.Http;
        using Microsoft.Extensions.DependencyInjection;

        namespace Shop;

        public static class Program
        {
            public static void Main(string[] args)
            {
                var builder = WebApplication.CreateBuilder(args);
                builder.Services.AddCookiePolicy(options =>
                {
                    options.HttpOnly = HttpOnlyPolicy.Always;
                    options.Secure = CookieSecurePolicy.SameAsRequest;
                });
                var app = builder.Build();
                app.UseCookiePolicy();
                app.Run();
            }
        }
        """;

    private const string SessionFile = """
        using Microsoft.AspNetCore.Http;

        namespace Shop;

        public static class Session
        {
            public static void Start(HttpContext context, string id)
            {
                context.Response.Cookies.Append("sid", id);
                context.Response.Cookies.Append("theme", "dark", new CookieOptions { Path = "/" });
            }
        }
        """;

    [AspNetPackFact]
    public void The_hand_written_cors_shapes_match_the_real_reference_pack()
    {
        var findings = Run([new SourceFile("CorsSetup.cs", CorsFile)], (Cors, CorsPattern.Apply));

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

    [AspNetPackFact]
    public void A_global_cookie_policy_silences_the_flags_it_enforces_against_the_real_reference_pack()
    {
        var findings = Run([new SourceFile("Program.cs", ProgramFile), new SourceFile("Session.cs", SessionFile)], (CookieHttpOnly, CookieFlagPattern.HttpOnly), (CookieSecure, CookieFlagPattern.Secure));

        Assert.Equal(["9 cookie-secure", "10 cookie-secure"], findings.Select(finding => $"{finding.Line} {finding.Check}"));
    }

    private static List<Finding> Run(SourceFile[] files, params (string Id, Action<WalkContext, string> Apply)[] rows)
    {
        var (compilation, trees) = AspNetPack.Compile(files);
        return AspNetPack.Walk(compilation, trees, files, rows).OrderBy(finding => finding.Line).ToList();
    }
}
