using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class RootedActionRoutePatternTests
{
    [Theory]
    [InlineData("[Route(\"api/orders\")] public class OrdersController : ControllerBase { [HttpGet(\"/all\")] public IActionResult All() => Ok(); }", "\"/all\"")]
    [InlineData("[Route(\"api/orders\")] public class OrdersController : ControllerBase { [Route(\"~/all\")] public IActionResult All() => Ok(); }", "\"~/all\"")]
    [InlineData("[Route(\"api/[controller]\")] public abstract class ApiBase : ControllerBase { } public class OrdersController : ApiBase { [HttpGet(\"/all\")] public IActionResult All() => Ok(); }", "\"/all\"")]
    public void Apply_reports_a_rooted_action_template_under_a_controller_template(string declaration, string reported)
    {
        var (source, findings) = Run(declaration);

        Assert.Equal(MatchFixtures.ColumnOfLast(source, reported), Assert.Single(findings).Column);
    }

    [Theory]
    [InlineData("[Route(\"api/orders\")] public class OrdersController : ControllerBase { [HttpGet(\"all\")] public IActionResult All() => Ok(); }")]
    [InlineData("public class OrdersController : ControllerBase { [HttpGet(\"/all\")] public IActionResult All() => Ok(); }")]
    [InlineData("[Route(\"/api\")] public class OrdersController : ControllerBase { [HttpGet(\"all\")] public IActionResult All() => Ok(); }")]
    [InlineData("[Route(\"api/orders\")] public class OrdersController : ControllerBase { [HttpGet(\"/all\")] [NonAction] public IActionResult All() => Ok(); }")]
    [InlineData("public static class Endpoints { public static void Map(WebApplication app) => app.MapGroup(\"api\").MapGet(\"/all\", () => 1); }")]
    public void Apply_skips_relative_templates_controllers_without_a_template_and_endpoints(string declaration)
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
        RootedActionRoutePattern.Apply(ctx, MatchFixtures.Id);
        return (source, ctx.Findings);
    }
}
