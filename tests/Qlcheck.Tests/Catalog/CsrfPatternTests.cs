using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class CsrfPatternTests
{
    [Theory]
    [InlineData("public class OrdersController : ControllerBase { [IgnoreAntiforgeryToken] public IActionResult Post() => Ok(); }", "IgnoreAntiforgeryToken]")]
    [InlineData("[IgnoreAntiforgeryToken] public class OrdersController : ControllerBase { }", "IgnoreAntiforgeryToken]")]
    [InlineData("public static class Setup { public static void Configure(MvcOptions options) => options.Filters.Add(new IgnoreAntiforgeryTokenAttribute()); }", "new IgnoreAntiforgeryTokenAttribute()")]
    [InlineData("public static class Setup { public static void Configure(MvcOptions options) => options.Filters.Add<IgnoreAntiforgeryTokenAttribute>(); }", "IgnoreAntiforgeryTokenAttribute>")]
    [InlineData("public static class Setup { public static void Map(WebApplication app) => app.MapPost(\"orders\", () => 1).DisableAntiforgery(); }", "DisableAntiforgery(); }")]
    [InlineData("public class OrdersController : ControllerBase { [RequireAntiforgeryToken(false)] public IActionResult Post() => Ok(); }", "RequireAntiforgeryToken(false)")]
    public void Apply_reports_antiforgery_being_turned_off(string declaration, string reported)
    {
        var (source, findings) = Run(declaration);

        Assert.Equal(MatchFixtures.ColumnOfLast(source, reported), Assert.Single(findings).Column);
    }

    [Theory]
    [InlineData("public class OrdersController : ControllerBase { [ValidateAntiForgeryToken] public IActionResult Post() => Ok(); }")]
    [InlineData("public class OrdersController : ControllerBase { [RequireAntiforgeryToken] public IActionResult Post() => Ok(); }")]
    [InlineData("public class OrdersController : ControllerBase { [RequireAntiforgeryToken(true)] public IActionResult Post() => Ok(); }")]
    [InlineData("public static class Mine { public static void DisableAntiforgery(this object o) { } public static void Use(object o) => o.DisableAntiforgery(); }")]
    [InlineData("public class OrdersController : ControllerBase { [Mine.IgnoreAntiforgeryToken] public IActionResult Post() => Ok(); }")]
    public void Apply_skips_validation_and_user_types(string declaration)
    {
        Assert.Empty(Run(declaration).Findings);
    }

    private static (string Source, IReadOnlyList<Finding> Findings) Run(string declaration)
    {
        var source = $$"""
            using Microsoft.AspNetCore.Antiforgery;
            using Microsoft.AspNetCore.Builder;
            using Microsoft.AspNetCore.Mvc;

            namespace Mine { public sealed class IgnoreAntiforgeryTokenAttribute : System.Attribute { } }

            {{declaration}}

            {{AspNetCoreStubs.Source}}
            """;
        var ctx = MatchFixtures.Context(source);
        CsrfPattern.Apply(ctx, MatchFixtures.Id);
        return (source, ctx.Findings);
    }
}
