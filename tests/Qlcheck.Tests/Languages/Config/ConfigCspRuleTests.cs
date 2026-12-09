using Qlcheck.Languages;
using Qlcheck.Languages.Config;

namespace Qlcheck.Tests;

// config-restrictive-csp (plan 42 D3-D5): a permissive Content-Security-Policy in IIS `<customHeaders>`, judged by the
// shared `ContentSecurityPolicy.IsPermissive`, at the header's value attribute. A tight policy, the report-only header,
// test paths and development files stay quiet.
public sealed class ConfigCspRuleTests : IDisposable
{
    private const string Csp = "config-restrictive-csp";

    private const string WebConfig = "web.config";

    private const string Permissive = "default-src * 'unsafe-inline'";

    private readonly string _dir = Directory.CreateTempSubdirectory("qlcheck_csp_").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    public static TheoryData<string, string> Reported() => new()
    {
        { WebConfig, Headers("Content-Security-Policy", Permissive) },
        { WebConfig, Headers("content-security-policy", "script-src 'self' 'unsafe-eval'") },
        {
            "Web.Release.config",
            "<configuration xmlns:xdt=\"http://schemas.microsoft.com/XML-Document-Transform\">\n  <system.webServer>\n    <httpProtocol>\n      <customHeaders>\n        <add name=\"Content-Security-Policy\" value=\"default-src 'self'; script-src 'self' 'unsafe-inline'\" xdt:Transform=\"Insert\" />\n      </customHeaders>\n    </httpProtocol>\n  </system.webServer>\n</configuration>\n"
        },
    };

    public static TheoryData<string, string> Quiet() => new()
    {
        { WebConfig, Headers("Content-Security-Policy", "default-src 'self'") },
        { WebConfig, Headers("Content-Security-Policy-Report-Only", Permissive) },
        { WebConfig, Headers("Content-Security-Policy", "script-src 'self' 'unsafe-inline' 'nonce-r4nd0m'") },
        { WebConfig, Headers("X-Content-Security-Policy", Permissive) },
        { "Web.Development.config", Headers("Content-Security-Policy", Permissive) },
        { "Tests/Site.Tests/web.config", Headers("Content-Security-Policy", Permissive) },
    };

    [Theory]
    [MemberData(nameof(Reported))]
    public void A_permissive_policy_in_custom_headers_is_reported_at_its_value(string name, string text)
    {
        var finding = Assert.Single(Run(name, text));

        Assert.Equal(Csp, finding.Check);
        Assert.Equal(ConfigText.PositionOf(text, "value="), (finding.Line, finding.Column));
    }

    [Theory]
    [MemberData(nameof(Quiet))]
    public void Tight_report_only_other_headers_development_files_and_test_paths_stay_quiet(string name, string text)
    {
        Assert.Empty(Run(name, text));
    }

    private static string Headers(string header, string policy) =>
        $"<configuration>\n  <system.webServer>\n    <httpProtocol>\n      <customHeaders>\n        <add name=\"{header}\" value=\"{policy}\" />\n      </customHeaders>\n    </httpProtocol>\n  </system.webServer>\n</configuration>\n";

    private List<Finding> Run(string relative, string text)
    {
        var path = Path.Combine(_dir, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
        var language = new ConfigLanguage();
        var source = new SourceScan.LoadedSource(path, new SourceFile(relative, text));
        var checks = language.Checks.Where(check => check.Id == Csp).ToList();
        return [.. language.Execute([source], checks, RunInputs.None).Findings];
    }
}
