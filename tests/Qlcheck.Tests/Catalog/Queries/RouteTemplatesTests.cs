using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Tests;

public sealed class RouteTemplatesTests
{
    [Fact]
    public void Of_gives_attribute_templates_with_their_site()
    {
        var templates = Run("""
            [Route("api/orders")]
            public class OrdersController : ControllerBase
            {
                [HttpGet("all")] public IActionResult All() => Ok();
                [HttpPost] public IActionResult Post() => Ok();
                [AcceptVerbs("GET", "HEAD", Route = "head")] public IActionResult Head() => Ok();
                [Route("one")] public IActionResult One() => Ok();
            }
            """);

        Assert.Equal(
            ["api/orders Type OrdersController", "all Method All", "head Method Head", "one Method One"],
            templates.Select(template => $"{template.Value} {template.Site} {template.Owner?.Name}"));
    }

    [Fact]
    public void Of_gives_endpoint_patterns_and_handlers()
    {
        var templates = Run("""
            public static class Endpoints
            {
                public static void Map(WebApplication app)
                {
                    app.MapGet("orders/{id}", (int id) => id);
                    app.MapGroup("api").MapPost(handler: Post, pattern: "orders");
                }

                static int Post() => 1;
            }
            """);

        Assert.Equal(
            ["orders/{id} Endpoint (int id) => id", "api Endpoint ", "orders Endpoint Post"],
            templates.Select(template => $"{template.Value} {template.Site} {template.Handler}"));
    }

    [Fact]
    public void Of_skips_attributes_and_methods_that_are_not_routes()
    {
        var templates = Run("""
            [System.Obsolete("api/orders")]
            public class Orders
            {
                public static void MapGet(string pattern) { }
                public void M() => MapGet("x");
            }
            """);

        Assert.Empty(templates);
    }

    private static IReadOnlyList<RouteTemplate> Run(string declaration)
    {
        var ctx = MatchFixtures.Context($$"""
            using Microsoft.AspNetCore.Builder;
            using Microsoft.AspNetCore.Mvc;

            {{declaration}}

            {{AspNetCoreStubs.Source}}
            """);
        return RouteTemplates.Of(ctx).ToList();
    }
}
