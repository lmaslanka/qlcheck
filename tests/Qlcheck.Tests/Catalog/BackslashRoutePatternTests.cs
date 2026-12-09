using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class BackslashRoutePatternTests
{
    [Theory]
    [InlineData("public class OrdersController : ControllerBase { [HttpGet(\"orders\\\\{id}\")] public IActionResult Get(int id) => Ok(); }", "\"orders\\\\{id}\"", "\"orders/{id}\"")]
    [InlineData("[Route(@\"api\\orders\")] public class OrdersController : ControllerBase { }", "@\"api\\orders\"", "@\"api/orders\"")]
    [InlineData("public static class Endpoints { public static void Map(WebApplication app) => app.MapGet(\"a\\\\b\", () => 1); }", "\"a\\\\b\"", "\"a/b\"")]
    [InlineData("public class OrdersController : ControllerBase { const string T = \"a\\\\b\"; [HttpGet(T)] public IActionResult Get() => Ok(); }", "T)]", null)]
    public void Apply_reports_a_backslash_in_a_route_template(string declaration, string reported, string? replacement)
    {
        var (source, findings) = Run(declaration);

        var finding = Assert.Single(findings);
        Assert.Equal(MatchFixtures.ColumnOfLast(source, reported), finding.Column);
        Assert.Equal(replacement, finding.Replacement);
    }

    [Theory]
    [InlineData("public class OrdersController : ControllerBase { [HttpGet(\"orders/{id}\")] public IActionResult Get(int id) => Ok(); }")]
    [InlineData("public class OrdersController : ControllerBase { [HttpGet(\"{id:regex(^\\\\d+$)}\")] public IActionResult Get(int id) => Ok(); }")]
    [InlineData("[System.Obsolete(\"a\\\\b\")] public class OrdersController : ControllerBase { }")]
    public void Apply_skips_forward_slashes_constraints_and_other_attributes(string declaration)
    {
        Assert.Empty(Run(declaration).Findings);
    }

    private static (string Source, IReadOnlyList<Finding> Findings) Run(string declaration)
    {
        var source = $$"""
            using Microsoft.AspNetCore.Builder;
            using Microsoft.AspNetCore.Mvc;

            {{declaration}}

            {{AspNetCoreStubs.Source}}
            """;
        var ctx = MatchFixtures.Context(source);
        BackslashRoutePattern.Apply(ctx, MatchFixtures.Id);
        return (source, ctx.Findings);
    }
}
