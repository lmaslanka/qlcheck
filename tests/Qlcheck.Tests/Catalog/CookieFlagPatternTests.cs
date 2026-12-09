using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class CookieFlagPatternTests
{
    [Theory]
    [InlineData("Response.Cookies.Append(\"sid\", id, new CookieOptions { Secure = true });", "new CookieOptions")]
    [InlineData("Response.Cookies.Append(\"sid\", id, new() { Secure = true });", "new() { Secure")]
    [InlineData("Response.Cookies.Append(\"sid\", id, Options()); static CookieOptions Options() => new CookieOptions { Path = \"/\" };", "new CookieOptions { Path")]
    [InlineData("Response.Cookies.Append(\"sid\", id);", "Response.Cookies.Append(\"sid\", id)")]
    public void HttpOnly_reports_a_cookie_without_the_flag(string statement, string reported)
    {
        var (source, findings) = Run(statement, CookieFlagPattern.HttpOnly);

        Assert.Equal(MatchFixtures.ColumnOfLast(source, reported), Assert.Single(findings).Column);
    }

    [Theory]
    [InlineData("Response.Cookies.Append(\"sid\", id, new CookieOptions { HttpOnly = true });")]
    [InlineData("Response.Cookies.Append(\"sid\", id, new CookieOptions { HttpOnly = false });")]
    [InlineData("Response.Cookies.Append(\"sid\", id, new CookieOptions { HttpOnly = flag });")]
    [InlineData("var o = new CookieOptions(); o.HttpOnly = true; Response.Cookies.Append(\"sid\", id, o);")]
    [InlineData("Response.Cookies.Append(\"sid\", id, new CookieOptions(Shared));")]
    [InlineData("Response.Cookies.Delete(\"sid\", new CookieOptions { Path = \"/\" });")]
    [InlineData("var b = new CookieBuilder { Name = \"sid\" };")]
    [InlineData("var mine = new Mine.CookieOptions();")]
    public void HttpOnly_skips_a_set_flag_copies_deletes_builders_and_user_types(string statement)
    {
        Assert.Empty(Run(statement, CookieFlagPattern.HttpOnly).Findings);
    }

    [Fact]
    public void HttpOnly_skips_test_files()
    {
        Assert.Empty(Run("Response.Cookies.Append(\"sid\", id);", CookieFlagPattern.HttpOnly, "tests/SessionTests.cs").Findings);
    }

    [Theory]
    [InlineData("Response.Cookies.Append(\"sid\", id, new CookieOptions { HttpOnly = true });", "new CookieOptions")]
    [InlineData("Response.Cookies.Append(\"sid\", id);", "Response.Cookies.Append(\"sid\", id)")]
    public void Secure_reports_a_cookie_without_the_flag(string statement, string reported)
    {
        var (source, findings) = Run(statement, CookieFlagPattern.Secure);

        Assert.Equal(MatchFixtures.ColumnOfLast(source, reported), Assert.Single(findings).Column);
    }

    [Theory]
    [InlineData("Response.Cookies.Append(\"sid\", id, new CookieOptions { Secure = true });")]
    [InlineData("Response.Cookies.Append(\"sid\", id, new CookieOptions { Secure = flag });")]
    [InlineData("var o = new CookieOptions(); o.Secure = true; Response.Cookies.Append(\"sid\", id, o);")]
    public void Secure_skips_a_set_flag(string statement)
    {
        Assert.Empty(Run(statement, CookieFlagPattern.Secure).Findings);
    }

    [Fact]
    public void A_cookie_missing_both_flags_gets_one_finding_per_row()
    {
        const string Statement = "Response.Cookies.Append(\"sid\", id, new CookieOptions { Path = \"/\" });";

        Assert.Single(Run(Statement, CookieFlagPattern.HttpOnly).Findings);
        Assert.Single(Run(Statement, CookieFlagPattern.Secure).Findings);
    }

    private const string TwoCookies = "Response.Cookies.Append(\"k\", id); Response.Cookies.Append(\"v\", id, new CookieOptions());";

    [Theory]
    [InlineData(null, 2, 2)]
    [InlineData(CookiePolicyTests.BothAlways, 0, 0)]
    [InlineData(CookiePolicyTests.SecureSameAsRequest, 0, 2)]
    [InlineData(CookiePolicyTests.NotUsed, 2, 2)]
    [InlineData(CookiePolicyTests.DevelopmentOnly, 2, 2)]
    [InlineData(CookiePolicyTests.UsedAlone, 2, 2)]
    [InlineData(CookiePolicyTests.NoneEnforced, 2, 2)]
    public void A_global_cookie_policy_enforcing_a_flag_silences_its_row(string? policy, int httpOnly, int secure)
    {
        Assert.Equal(httpOnly, Run(TwoCookies, CookieFlagPattern.HttpOnly, policy: policy).Findings.Count);
        Assert.Equal(secure, Run(TwoCookies, CookieFlagPattern.Secure, policy: policy).Findings.Count);
    }

    private static (string Source, IReadOnlyList<Finding> Findings) Run(string statement, Action<WalkContext, string> apply, string path = "Repo.cs", string? policy = null)
    {
        var source = $$"""
            using Microsoft.AspNetCore.Http;
            using Microsoft.AspNetCore.Mvc;

            namespace Mine { public class CookieOptions { } }

            public class SessionController : ControllerBase
            {
                private static readonly CookieOptions Shared = new() { HttpOnly = true, Secure = true };

                private HttpResponse Response => HttpContext.Response;

                [HttpPost]
                public IActionResult Login(string id, bool flag)
                {
                    {{statement}}
                    return Ok();
                }
            }

            {{AspNetCoreStubs.Source}}
            """;
        var ctx = MatchFixtures.Context(source, path: path, otherFiles: policy is null ? null : [CookiePolicyTests.Startup(policy)]);
        apply(ctx, MatchFixtures.Id);
        return (source, ctx.Findings);
    }
}
