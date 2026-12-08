using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class CorsPatternTests
{
    private const string Base = "message";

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

    private static IReadOnlyList<Finding> Run(string statement)
    {
        var ctx = MatchFixtures.Context($$"""
            using System;
            using System.Collections.Generic;
            using Microsoft.AspNetCore.Cors.Infrastructure;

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

                public class CorsOptions
                {
                    public void AddPolicy(string name, Action<CorsPolicyBuilder> configurePolicy) { }
                }
            }

            class Widget
            {
                public Widget AllowAnyOrigin() => this;
            }

            class C
            {
                void M(CorsPolicyBuilder b, CorsOptions o, string[] fromConfig, HashSet<string> allowed)
                {
                    {{statement}}
                }
            }
            """);
        CorsPattern.Apply(ctx, MatchFixtures.Id);
        return ctx.Findings;
    }
}
