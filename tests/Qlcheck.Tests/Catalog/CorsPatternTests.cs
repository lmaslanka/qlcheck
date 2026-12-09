using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class CorsPatternTests
{
    private const string Base = "message";

    private const string EchoProperty = "context.Response.Headers.AccessControlAllowOrigin = context.Request.Headers.Origin;";

    private const string EchoIndexer = "context.Response.Headers[\"Access-Control-Allow-Origin\"] = context.Request.Headers[\"Origin\"].ToString();";

    private const string EchoLocal = "var origin = context.Request.Headers.Origin; context.Response.Headers.AccessControlAllowOrigin = origin;";

    private const string EchoAfterNullTest = "var origin = context.Request.Headers.Origin; if (!string.IsNullOrEmpty(origin)) { context.Response.Headers.AccessControlAllowOrigin = origin; }";

    private const string EchoAfterCountTest = "if (context.Request.Headers.Origin is not null && context.Request.Headers.Origin.Length > 0) { context.Response.Headers.Append(HeaderNames.AccessControlAllowOrigin, context.Request.Headers[HeaderNames.Origin]); }";

    [Theory]
    [InlineData("b.AllowAnyOrigin();")]
    [InlineData("b.WithOrigins(\"*\");")]
    [InlineData("b.WithOrigins(new[] { \"*\" });")]
    [InlineData("b.WithOrigins([\"*\"]);")]
    [InlineData("_ = new CorsPolicyBuilder(\"*\");")]
    [InlineData("b.SetIsOriginAllowed(_ => true);")]
    [InlineData("b.SetIsOriginAllowed(delegate { return true; });")]
    public void Apply_reports_a_policy_open_to_any_origin(string statement)
    {
        var finding = Assert.Single(Run(statement));

        Assert.Equal(Base, finding.Message);
    }

    [Theory]
    [InlineData("b.AllowAnyOrigin().AllowCredentials();")]
    [InlineData("b.AllowCredentials().WithOrigins(\"*\");")]
    [InlineData("o.AddPolicy(\"x\", p => { p.AllowAnyOrigin(); p.AllowCredentials(); });")]
    [InlineData("_ = new CorsPolicyBuilder(\"*\").AllowCredentials();")]
    public void Apply_says_any_origin_with_credentials_throws(string statement)
    {
        var finding = Assert.Single(Run(statement));

        Assert.Contains("rejects with an `InvalidOperationException`", finding.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Apply_says_an_always_true_origin_check_with_credentials_lets_any_site_act_as_the_user()
    {
        var finding = Assert.Single(Run("b.SetIsOriginAllowed(_ => true).AllowCredentials();"));

        Assert.Contains("any website can send requests with the user's cookies", finding.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("new Widget().AllowAnyOrigin();")]
    [InlineData("b.WithOrigins(\"https://a.com\");")]
    [InlineData("b.WithOrigins(\"https://a.com\", \"*\");")]
    [InlineData("b.WithOrigins(fromConfig);")]
    [InlineData("b.SetIsOriginAllowed(origin => allowed.Contains(origin));")]
    [InlineData("b.SetIsOriginAllowed(_ => false);")]
    public void Apply_skips_listed_origins_real_checks_and_user_types(string statement)
    {
        Assert.Empty(Run(statement));
    }

    [Theory]
    [InlineData("context.Response.Headers.AccessControlAllowOrigin = \"*\";")]
    [InlineData("context.Response.Headers[\"access-control-allow-origin\"] = \"*\";")]
    [InlineData("context.Response.Headers.Append(HeaderNames.AccessControlAllowOrigin, \"*\");")]
    public void Apply_reports_a_wildcard_origin_header_on_its_value(string statement)
    {
        var (source, findings) = RunWithSource(statement);

        var finding = Assert.Single(findings);
        Assert.Equal(Base, finding.Message);
        Assert.Equal(MatchFixtures.ColumnOfLast(source, "\"*\""), finding.Column);
    }

    [Theory]
    [InlineData("context.Response.Headers.AccessControlAllowOrigin = \"*\";")]
    [InlineData("context.Response.Headers[\"access-control-allow-origin\"] = \"*\";")]
    [InlineData("context.Response.Headers.Append(HeaderNames.AccessControlAllowOrigin, \"*\");")]
    public void Apply_says_a_wildcard_origin_header_with_the_credentials_header_breaks_credentialed_calls(string statement)
    {
        var finding = Assert.Single(Run($"Use(http => {{ {statement.Replace("context", "http", StringComparison.Ordinal)} http.Response.Headers.AccessControlAllowCredentials = \"true\"; }});"));

        Assert.Equal(CorsPattern.WildcardCredentialsMessage, finding.Message);
    }

    [Theory]
    [InlineData("context.Response.Headers[\"Access-Control-Allow-Credentials\"] = \"True\";")]
    [InlineData("context.Response.Headers.Append(HeaderNames.AccessControlAllowCredentials, \"true\");")]
    public void Apply_reads_the_credentials_header_written_any_way(string credentials)
    {
        var finding = Assert.Single(Run($"context.Response.Headers.AccessControlAllowOrigin = \"*\"; {credentials}"));

        Assert.Equal(CorsPattern.WildcardCredentialsMessage, finding.Message);
    }

    [Fact]
    public void Apply_counts_the_credentials_header_only_in_the_same_function()
    {
        var finding = Assert.Single(Run("Use(http => { http.Response.Headers.AccessControlAllowOrigin = \"*\"; }); context.Response.Headers.AccessControlAllowCredentials = \"true\";"));

        Assert.Equal(Base, finding.Message);
    }

    [Theory]
    [InlineData("context.Response.Headers.AccessControlAllowOrigin = \"https://a.com\";")]
    [InlineData("context.Response.Headers.AccessControlAllowOrigin = settings[\"Cors:Origin\"];")]
    [InlineData("context.Response.Headers[\"Access-Control-Allow-Headers\"] = \"*\";")]
    [InlineData("plain[\"Access-Control-Allow-Origin\"] = \"*\";")]
    public void Apply_skips_listed_or_configured_origins_and_other_headers(string statement)
    {
        Assert.Empty(Run(statement));
    }

    [Fact]
    public void Apply_reports_an_echoed_origin_on_its_value()
    {
        var (source, findings) = RunWithSource("context.Response.Headers.AccessControlAllowOrigin = context.Request.Headers.Origin;");

        var finding = Assert.Single(findings);
        Assert.Equal(Base, finding.Message);
        Assert.Equal(MatchFixtures.ColumnOfLast(source, "context.Request.Headers.Origin"), finding.Column);
    }

    [Theory]
    [InlineData(EchoProperty)]
    [InlineData(EchoIndexer)]
    [InlineData(EchoLocal)]
    [InlineData(EchoAfterNullTest)]
    [InlineData(EchoAfterCountTest)]
    public void Apply_reports_the_request_origin_echoed_unchecked(string statements)
    {
        var finding = Assert.Single(Run(statements));

        Assert.Equal(Base, finding.Message);
    }

    [Theory]
    [InlineData(EchoProperty)]
    [InlineData(EchoIndexer)]
    [InlineData(EchoLocal)]
    [InlineData(EchoAfterNullTest)]
    [InlineData(EchoAfterCountTest)]
    public void Apply_says_an_echoed_origin_with_credentials_lets_any_site_act_as_the_user(string statements)
    {
        var finding = Assert.Single(Run($"{statements} context.Response.Headers.AccessControlAllowCredentials = \"true\";"));

        Assert.Contains("any website can send requests with the user's cookies", finding.Message, StringComparison.Ordinal);
        Assert.Contains("or echo the request's `Origin` only when it is on that list", finding.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("var origin = context.Request.Headers.Origin; if (allowed.Contains(origin)) { context.Response.Headers.AccessControlAllowOrigin = origin; }")]
    [InlineData("var origin = context.Request.Headers.Origin; if (!IsAllowed(origin)) return; context.Response.Headers.AccessControlAllowOrigin = origin;")]
    [InlineData("if (allowed.Contains(context.Request.Headers.Origin)) { context.Response.Headers.AccessControlAllowOrigin = context.Request.Headers.Origin; }")]
    [InlineData("var origin = context.Request.Headers.Origin; origin = \"https://a.com\"; context.Response.Headers.AccessControlAllowOrigin = origin;")]
    [InlineData("var origin = context.Request.Headers.Origin; context.Response.Headers.AccessControlAllowOrigin = $\"{origin}/\";")]
    [InlineData("context.Response.Headers.AccessControlAllowOrigin = context.Request.Headers.ContentSecurityPolicy;")]
    public void Apply_skips_a_checked_replaced_or_other_origin(string statements)
    {
        Assert.Empty(Run(statements));
    }

    // D1, D2 of plan 43: a validator of the user's handed the request, or a local holding an origin check, in a condition.
    [Theory]
    [InlineData("if (!IsAllowedContext(context)) return; " + EchoProperty)]
    [InlineData("var origin = context.Request.Headers.Origin; if (!IsAllowedContext(context)) return; context.Response.Headers.AccessControlAllowOrigin = origin;")]
    [InlineData("if (!IsAllowedRequest(context.Request)) return; " + EchoProperty)]
    [InlineData("if (!context.Request.IsTrusted()) return; " + EchoIndexer)]
    [InlineData("var origin = context.Request.Headers.Origin.ToString(); var ok = allowed.Contains(origin); if (!ok) return; context.Response.Headers.AccessControlAllowOrigin = origin;")]
    [InlineData("var ok = IsAllowedContext(context); if (!ok) return; " + EchoProperty)]
    public void Apply_skips_an_echo_behind_a_validator_or_a_check_local(string statements)
    {
        Assert.Empty(Run(statements));
        Assert.Empty(Run($"{statements} context.Response.Headers.AccessControlAllowCredentials = \"true\";"));
    }

    [Theory]
    [InlineData("if (!context.Request.Headers.ContainsKey(\"Origin\")) return; " + EchoProperty)]
    [InlineData("if (context.Request.Path == \"/x\") return; " + EchoProperty)]
    [InlineData("var origin = context.Request.Headers.Origin.ToString(); var ok = string.IsNullOrEmpty(origin); if (ok) return; context.Response.Headers.AccessControlAllowOrigin = origin;")]
    [InlineData("var origin = context.Request.Headers.Origin.ToString(); var ok = allowed.Contains(origin); var go = ok; if (!go) return; context.Response.Headers.AccessControlAllowOrigin = origin;")]
    [InlineData("IsAllowedContext(context); " + EchoProperty)]
    [InlineData("var origin = context.Request.Headers.Origin.ToString(); var copy = origin; if (string.IsNullOrEmpty(copy)) return; context.Response.Headers.AccessControlAllowOrigin = origin;")]
    public void Apply_reports_an_echo_behind_a_presence_test_another_test_or_a_check_two_steps_away(string statements)
    {
        var finding = Assert.Single(Run(statements));

        Assert.Equal(Base, finding.Message);
    }

    [Theory]
    [InlineData("p.Origins.Add(\"*\");", "\"*\"")]
    [InlineData("_ = new CorsPolicy { Origins = { \"*\" } };", "\"*\"")]
    [InlineData("CorsPolicy policy = new() { Origins = { \"*\" } };", "\"*\"")]
    [InlineData("var policy = new CorsPolicy(); policy.Origins.Add(\"*\");", "\"*\"")]
    [InlineData("p.IsOriginAllowed = _ => true;", "p.IsOriginAllowed = _ => true")]
    [InlineData("_ = new CorsPolicy { IsOriginAllowed = origin => { return true; } };", "IsOriginAllowed = origin => { return true; }")]
    public void Apply_reports_a_hand_built_policy_open_to_any_origin(string statement, string reported)
    {
        var (source, findings) = RunWithSource(statement);

        var finding = Assert.Single(findings);
        Assert.Equal(Base, finding.Message);
        Assert.Equal(MatchFixtures.ColumnOfLast(source, reported), finding.Column);
    }

    [Theory]
    [InlineData("_ = new CorsPolicy { Origins = { \"*\" }, SupportsCredentials = true };")]
    [InlineData("p.Origins.Add(\"*\"); p.SupportsCredentials = true;")]
    [InlineData("var policy = new CorsPolicy { SupportsCredentials = true }; policy.Origins.Add(\"*\");")]
    [InlineData("var policy = new CorsPolicy { Origins = { \"*\" } }; policy.SupportsCredentials = true;")]
    public void Apply_says_a_hand_built_policy_with_any_origin_and_credentials_throws(string statement)
    {
        var finding = Assert.Single(Run(statement));

        Assert.Equal(CorsPattern.PolicyThrowsMessage, finding.Message);
    }

    [Theory]
    [InlineData("var policy = new CorsPolicy { SupportsCredentials = true }; policy.IsOriginAllowed = _ => true;")]
    [InlineData("_ = new CorsPolicy { IsOriginAllowed = _ => true, SupportsCredentials = true };")]
    [InlineData("p.SupportsCredentials = true; p.IsOriginAllowed = _ => true;")]
    public void Apply_says_a_hand_built_always_true_check_with_credentials_lets_any_site_act_as_the_user(string statement)
    {
        var finding = Assert.Single(Run(statement));

        Assert.Equal(CorsPattern.CredentialsMessage, finding.Message);
    }

    [Theory]
    [InlineData("p.Origins.Add(\"https://a.com\"); p.Origins.Add(\"*\");")]
    [InlineData("_ = new CorsPolicy { Origins = { \"https://a.com\", \"*\" } };")]
    [InlineData("var policy = new CorsPolicy { Origins = { \"https://a.com\" } }; policy.Origins.Add(\"*\");")]
    [InlineData("own.Origins.Add(\"*\");")]
    [InlineData("own.IsOriginAllowed = _ => true;")]
    [InlineData("p.IsOriginAllowed = o => allowed.Contains(o);")]
    [InlineData("p.SupportsCredentials = true;")]
    public void Apply_skips_listed_origins_real_checks_and_user_policies(string statement)
    {
        Assert.Empty(Run(statement));
    }

    [Fact]
    public void The_base_message_names_the_hand_written_fix()
    {
        Assert.Contains("where the header is written by hand, echo the request's `Origin` only when it is on that list", MatchFixtures.CatalogMessage("restrict-cors"), StringComparison.Ordinal);
    }

    private static IReadOnlyList<Finding> Run(string statement) => RunWithSource(statement).Findings;

    private static (string Source, IReadOnlyList<Finding> Findings) RunWithSource(string statement)
    {
        var source = $$"""
            using System;
            using System.Collections.Generic;
            using Microsoft.AspNetCore.Cors.Infrastructure;
            using Microsoft.AspNetCore.Http;
            using Microsoft.Net.Http.Headers;

            namespace Microsoft.AspNetCore.Cors.Infrastructure
            {
                public class CorsPolicyBuilder
                {
                    public CorsPolicyBuilder(params string[] origins) { }

                    public CorsPolicyBuilder AllowAnyOrigin() => this;

                    public CorsPolicyBuilder WithOrigins(params string[] origins) => this;

                    public CorsPolicyBuilder SetIsOriginAllowed(Func<string, bool> isOriginAllowed) => this;

                    public CorsPolicyBuilder AllowCredentials() => this;
                }

                public class CorsPolicy
                {
                    public IList<string> Origins { get; } = new List<string>();

                    public bool SupportsCredentials { get; set; }

                    public Func<string, bool> IsOriginAllowed { get; set; } = _ => false;
                }

                public class CorsOptions
                {
                    public void AddPolicy(string name, Action<CorsPolicyBuilder> configurePolicy) { }
                }
            }

            namespace Own
            {
                public class CorsPolicy
                {
                    public IList<string> Origins { get; } = new List<string>();

                    public Func<string, bool> IsOriginAllowed { get; set; } = _ => false;
                }
            }

            class Widget
            {
                public Widget AllowAnyOrigin() => this;
            }

            class C
            {
                void M(CorsPolicyBuilder b, CorsOptions o, string[] fromConfig, HashSet<string> allowed, HttpContext context, Dictionary<string, string> settings, Dictionary<string, string> plain, CorsPolicy p, Own.CorsPolicy own)
                {
                    {{statement}}
                }

                static void Use(Action<HttpContext> handler) { }

                static bool IsAllowed(string origin) => false;
                static bool IsAllowedContext(HttpContext context) => false;
                static bool IsAllowedRequest(HttpRequest request) => false;
            }

            static class RequestChecks
            {
                public static bool IsTrusted(this HttpRequest request) => false;
            }

            {{AspNetCoreStubs.Source}}
            """;
        var ctx = MatchFixtures.Context(source);
        CorsPattern.Apply(ctx, MatchFixtures.Id);
        return (source, ctx.Findings);
    }
}
