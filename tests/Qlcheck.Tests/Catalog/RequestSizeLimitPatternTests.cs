using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class RequestSizeLimitPatternTests
{
    private const string Stubs = """
        namespace Microsoft.AspNetCore.Server.Kestrel.Core { public class KestrelServerLimits { public long? MaxRequestBodySize { get; set; } } }
        namespace Microsoft.AspNetCore.Http.Features { public interface IHttpMaxRequestBodySizeFeature { long? MaxRequestBodySize { get; set; } } }
        namespace Microsoft.AspNetCore.Builder { public class IISServerOptions { public long? MaxRequestBodySize { get; set; } } }
        namespace Microsoft.AspNetCore.Server.HttpSys { public class HttpSysOptions { public long? MaxRequestBodySize { get; set; } } }
        """;

    [Theory]
    [InlineData("public class UploadController : ControllerBase { [DisableRequestSizeLimit] public IActionResult Post() => Ok(); }", "DisableRequestSizeLimit]")]
    [InlineData("public static class Setup { public static void Configure(KestrelServerLimits limits) => limits.MaxRequestBodySize = null; }", "limits.MaxRequestBodySize = null")]
    [InlineData("public static class Setup { public static void Configure(IHttpMaxRequestBodySizeFeature feature) => feature.MaxRequestBodySize = null; }", "feature.MaxRequestBodySize = null")]
    [InlineData("public static class Setup { public static IISServerOptions Create() => new() { MaxRequestBodySize = null }; }", "MaxRequestBodySize = null")]
    [InlineData("public static class Setup { public static HttpSysOptions Create() => new HttpSysOptions { MaxRequestBodySize = null }; }", "MaxRequestBodySize = null")]
    public void Apply_reports_an_unbounded_request_body(string declaration, string reported)
    {
        var (source, findings) = Run(declaration);

        Assert.Equal(MatchFixtures.ColumnOfLast(source, reported), Assert.Single(findings).Column);
    }

    [Theory]
    [InlineData("public class UploadController : ControllerBase { [RequestSizeLimit(100_000_000)] public IActionResult Post() => Ok(); }")]
    [InlineData("public static class Setup { public static void Configure(KestrelServerLimits limits) => limits.MaxRequestBodySize = long.MaxValue; }")]
    [InlineData("public static class Setup { public static void Configure(KestrelServerLimits limits) => limits.MaxRequestBodySize = 10_000_000; }")]
    [InlineData("public class Mine { public long? MaxRequestBodySize { get; set; } public void Reset() => MaxRequestBodySize = null; }")]
    public void Apply_skips_bounded_limits_and_other_properties(string declaration)
    {
        Assert.Empty(Run(declaration).Findings);
    }

    private static (string Source, IReadOnlyList<Finding> Findings) Run(string declaration)
    {
        var source = $$"""
            using Microsoft.AspNetCore.Builder;
            using Microsoft.AspNetCore.Http.Features;
            using Microsoft.AspNetCore.Mvc;
            using Microsoft.AspNetCore.Server.HttpSys;
            using Microsoft.AspNetCore.Server.Kestrel.Core;

            {{declaration}}

            {{Stubs}}

            {{AspNetCoreStubs.Source}}
            """;
        var ctx = MatchFixtures.Context(source);
        RequestSizeLimitPattern.Apply(ctx, MatchFixtures.Id);
        return (source, ctx.Findings);
    }
}
