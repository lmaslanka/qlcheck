using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class RestrictiveCspPatternTests
{
    [Theory]
    [InlineData("headers[\"Content-Security-Policy\"] = \"script-src 'self' 'unsafe-inline'\";", "\"script-src 'self' 'unsafe-inline'\"")]
    [InlineData("headers.Append(\"content-security-policy\", \"default-src *\");", "\"default-src *\"")]
    [InlineData("headers[HeaderNames.ContentSecurityPolicy] = \"default-src 'self'; script-src 'self' 'unsafe-eval'\";", "\"default-src 'self'; script-src 'self' 'unsafe-eval'\"")]
    [InlineData("headers.ContentSecurityPolicy = \"default-src 'unsafe-inline'\";", "\"default-src 'unsafe-inline'\"")]
    [InlineData("headers.TryAdd(\"Content-Security-Policy\", $\"script-src 'self' 'unsafe-eval' 'nonce-{nonce}'\");", "$\"script-src")]
    public void Apply_reports_a_policy_that_lets_any_script_run(string statement, string reported)
    {
        var (source, findings) = Run(statement);

        Assert.Equal(MatchFixtures.ColumnOfLast(source, reported), Assert.Single(findings).Column);
    }

    [Theory]
    [InlineData("headers[\"Content-Security-Policy\"] = \"default-src 'self'\";")]
    [InlineData("headers[\"Content-Security-Policy\"] = \"default-src *; script-src 'self'\";")]
    [InlineData("headers[\"Content-Security-Policy\"] = $\"script-src 'nonce-{nonce}' 'unsafe-inline'\";")]
    [InlineData("headers[\"Content-Security-Policy\"] = \"script-src 'sha256-abc' 'unsafe-inline'\";")]
    [InlineData("headers[\"Content-Security-Policy\"] = \"default-src 'self'; style-src 'unsafe-inline'\";")]
    [InlineData("headers[\"Content-Security-Policy-Report-Only\"] = \"default-src *\";")]
    [InlineData("headers[HeaderNames.ContentSecurityPolicyReportOnly] = \"default-src *\";")]
    [InlineData("headers[\"Content-Security-Policy\"] = policy;")]
    public void Apply_skips_restrictive_policies_report_only_and_unknown_values(string statement)
    {
        Assert.Empty(Run(statement).Findings);
    }

    private static (string Source, IReadOnlyList<Finding> Findings) Run(string statement)
    {
        var source = $$"""
            using Microsoft.AspNetCore.Http;
            using Microsoft.Net.Http.Headers;

            class SecurityHeaders
            {
                void Add(IHeaderDictionary headers, string nonce, string policy)
                {
                    {{statement}}
                }
            }

            {{AspNetCoreStubs.Source}}
            """;
        var ctx = MatchFixtures.Context(source);
        RestrictiveCspPattern.Apply(ctx, MatchFixtures.Id);
        return (source, ctx.Findings);
    }
}
