using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class ModelBindingPatternTests
{
    [Theory]
    [InlineData("public IActionResult Get() => Ok(Request.Query[\"name\"]);", "Request.Query")]
    [InlineData("public IActionResult Post() => Ok(Request.Form[\"name\"]);", "Request.Form")]
    [InlineData("public IActionResult Get() => Ok(HttpContext.Request.Query[Key]);", "HttpContext.Request.Query")]
    [InlineData("public IActionResult Get() { System.Func<string> read = () => Request.Query[\"name\"]; return Ok(read()); }", "Request.Query")]
    public void Apply_reports_a_constant_key_read_in_an_action(string member, string reported)
    {
        var (source, findings) = Run(member);

        Assert.Equal(MatchFixtures.ColumnOfLast(source, reported), Assert.Single(findings).Column);
    }

    [Theory]
    [InlineData("public IActionResult Get(string key) => Ok(Request.Query[key]);")]
    [InlineData("public IActionResult Get() => Ok(Request.Headers[\"name\"]);")]
    [InlineData("public IActionResult Get() => Ok(Request.Body);")]
    [InlineData("public IActionResult Get() => Ok(Request.Query.TryGetValue(\"name\", out var value));")]
    [InlineData("private string Read() => Request.Query[\"name\"];")]
    public void Apply_skips_variable_keys_other_members_and_non_actions(string member)
    {
        Assert.Empty(Run(member).Findings);
    }

    [Fact]
    public void Apply_skips_a_non_controller_class()
    {
        Assert.Empty(Run("public string Get(Microsoft.AspNetCore.Http.HttpRequest request) => request.Query[\"name\"];", "public class Orders").Findings);
    }

    private static (string Source, IReadOnlyList<Finding> Findings) Run(string member, string header = "public class OrdersController : ControllerBase")
    {
        var source = $$"""
            using Microsoft.AspNetCore.Mvc;

            {{header}}
            {
                private const string Key = "name";

                {{member}}
            }

            {{AspNetCoreStubs.Source}}
            """;
        var ctx = MatchFixtures.Context(source);
        ModelBindingPattern.Apply(ctx, MatchFixtures.Id);
        return (source, ctx.Findings);
    }
}
