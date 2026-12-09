using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class HttpVerbAttributePatternTests
{
    [Theory]
    [InlineData("[ApiController] public class OrdersController : ControllerBase { public IActionResult List() => Ok(); }", "")]
    [InlineData("[ApiController] public class OrdersController : ControllerBase { [Route(\"x\")] public IActionResult List() => Ok(); }", "")]
    [InlineData("[ApiController] public abstract class ApiBase : ControllerBase { } public class OrdersController : ApiBase { public IActionResult List() => Ok(); }", "")]
    [InlineData("public class OrdersController : ControllerBase { public IActionResult List() => Ok(); }", "[assembly: ApiController]")]
    public void Apply_reports_an_api_action_without_a_verb(string declaration, string assembly)
    {
        var (source, findings) = Run(declaration, assembly);

        Assert.Equal(MatchFixtures.ColumnOfLast(source, "List()"), Assert.Single(findings).Column);
    }

    [Theory]
    [InlineData("[ApiController] public class OrdersController : ControllerBase { [HttpGet] public IActionResult List() => Ok(); }")]
    [InlineData("[ApiController] public class OrdersController : ControllerBase { [AcceptVerbs(\"GET\")] public IActionResult List() => Ok(); }")]
    [InlineData("[ApiController] public class OrdersController : ControllerBase { [NonAction] public IActionResult List() => Ok(); }")]
    [InlineData("[ApiController] public class OrdersController : ControllerBase { public static IActionResult List() => new OkResult(); }")]
    [InlineData("[ApiController] public class OrdersController : ControllerBase { public override string ToString() => \"\"; }")]
    [InlineData("[ApiController] public class OrdersController : ControllerBase { private IActionResult List() => Ok(); }")]
    [InlineData("public class OrdersController : ControllerBase { public IActionResult List() => Ok(); }")]
    public void Apply_skips_verbs_non_actions_and_non_api_controllers(string declaration)
    {
        Assert.Empty(Run(declaration).Findings);
    }

    private static (string Source, IReadOnlyList<Finding> Findings) Run(string declaration, string assembly = "")
    {
        var source = $$"""
            using Microsoft.AspNetCore.Mvc;
            {{assembly}}

            {{declaration}}

            {{AspNetCoreStubs.Source}}
            """;
        var ctx = MatchFixtures.Context(source);
        HttpVerbAttributePattern.Apply(ctx, MatchFixtures.Id);
        return (source, ctx.Findings);
    }
}
