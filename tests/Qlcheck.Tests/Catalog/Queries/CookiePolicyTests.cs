using Microsoft.CodeAnalysis;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Tests;

public sealed class CookiePolicyTests
{
    private const string HttpOnly = "HttpOnly";

    private const string Secure = "Secure";

    internal const string BothAlways = "services.AddCookiePolicy(o => { o.HttpOnly = HttpOnlyPolicy.Always; o.Secure = CookieSecurePolicy.Always; }); app.UseCookiePolicy();";

    internal const string SecureSameAsRequest = "services.AddCookiePolicy(o => { o.HttpOnly = HttpOnlyPolicy.Always; o.Secure = CookieSecurePolicy.SameAsRequest; }); app.UseCookiePolicy();";

    internal const string NotUsed = "services.AddCookiePolicy(o => { o.HttpOnly = HttpOnlyPolicy.Always; o.Secure = CookieSecurePolicy.Always; });";

    internal const string DevelopmentOnly = "if (isDevelopment) { services.AddCookiePolicy(o => { o.HttpOnly = HttpOnlyPolicy.Always; o.Secure = CookieSecurePolicy.Always; }); } app.UseCookiePolicy();";

    internal const string UsedAlone = "app.UseCookiePolicy();";

    internal const string NoneEnforced = "services.AddCookiePolicy(o => { o.HttpOnly = HttpOnlyPolicy.None; o.Secure = CookieSecurePolicy.None; }); app.UseCookiePolicy();";

    [Theory]
    [InlineData(BothAlways)]
    [InlineData("app.UseCookiePolicy(new CookiePolicyOptions { HttpOnly = HttpOnlyPolicy.Always, Secure = CookieSecurePolicy.Always });")]
    [InlineData("var options = new CookiePolicyOptions(); options.Secure = CookieSecurePolicy.Always; options.HttpOnly = HttpOnlyPolicy.Always; app.UseCookiePolicy(options);")]
    public void Enforces_both_flags_set_to_always_with_the_middleware(string body)
    {
        var compilation = Compile(body);

        Assert.True(CookiePolicy.Enforces(compilation, HttpOnly));
        Assert.True(CookiePolicy.Enforces(compilation, Secure));
    }

    [Fact]
    public void Enforces_each_flag_alone()
    {
        var compilation = Compile(SecureSameAsRequest);

        Assert.True(CookiePolicy.Enforces(compilation, HttpOnly));
        Assert.False(CookiePolicy.Enforces(compilation, Secure));
    }

    [Theory]
    [InlineData(NotUsed)]
    [InlineData(DevelopmentOnly)]
    [InlineData("services.AddCookiePolicy(o => o.HttpOnly = isDevelopment ? HttpOnlyPolicy.None : HttpOnlyPolicy.Always); app.UseCookiePolicy();")]
    [InlineData("foreach (var _ in new[] { 1 }) { services.AddCookiePolicy(o => o.HttpOnly = HttpOnlyPolicy.Always); } app.UseCookiePolicy();")]
    [InlineData(UsedAlone)]
    [InlineData(NoneEnforced)]
    [InlineData("var own = new Own.CookiePolicyOptions(); own.HttpOnly = HttpOnlyPolicy.Always; app.UseCookiePolicy();")]
    public void Does_not_enforce_without_the_middleware_or_an_unconditional_always(string body)
    {
        Assert.False(CookiePolicy.Enforces(Compile(body), HttpOnly));
    }

    [Fact]
    public void A_generated_file_does_not_count()
    {
        Assert.False(CookiePolicy.Enforces(Compile(BothAlways, "Startup.g.cs"), HttpOnly));
    }

    internal static string Startup(string body) => $$"""
        using Microsoft.AspNetCore.Builder;
        using Microsoft.AspNetCore.CookiePolicy;
        using Microsoft.AspNetCore.Http;
        using Microsoft.Extensions.DependencyInjection;

        namespace Own { public class CookiePolicyOptions { public HttpOnlyPolicy HttpOnly { get; set; } } }

        public static class Startup
        {
            public static void Configure(IServiceCollection services, IApplicationBuilder app, bool isDevelopment)
            {
                {{body}}
            }
        }
        """;

    private static Compilation Compile(string body, string path = "Startup.cs")
    {
        var compilation = CSharpCompilations.Create("web", [
            CSharpTrees.Parse(new SourceFile(path, Startup(body))),
            CSharpTrees.Parse(new SourceFile("Stubs.cs", AspNetCoreStubs.Source)),
        ]);
        Assert.Empty(compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));
        return compilation;
    }
}
