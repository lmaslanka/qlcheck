using Qlcheck.Languages;
using Qlcheck.Languages.Config;

namespace Qlcheck.Tests;

// config-cleartext-protocol (plan 38): a clear-text URL to a real host in every format the config Language reads,
// positioned at the entry (the value; in XML the attribute, as the reader places every attribute entry); local, example, namespace and single-label hosts, listen-address and schema keys,
// development files and test paths stay quiet.
public sealed class ConfigCleartextRuleTests : IDisposable
{
    private const string Cleartext = "config-cleartext-protocol";

    private const string EnvFile = ".env";

    private const string Bad = "http://payments.corp.io/api";

    private const string BadSettings = $$"""{ "Payments": { "BaseUrl": "{{Bad}}" } }""";

    // OpenAPI's documentation links (plan 42 D11): shown to people, not fetched by the service.
    private const string OpenApiDocs = """
        openapi: 3.0.1
        info:
          termsOfService: http://terms.corp.io
          contact:
            url: http://support.corp.io
          license:
            url: http://www.apache.org/licenses/LICENSE-2.0.html
        externalDocs:
          url: http://docs.corp.io
        tags:
          - name: orders
            externalDocs:
              url: http://docs.corp.io/orders
        """;

    private readonly string _dir = Directory.CreateTempSubdirectory("qlcheck_cleartext_").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    public static TheoryData<string, string, string> Reported() => new()
    {
        { "appsettings.Production.json", $"{{\n  \"Payments\": {{\n    \"BaseUrl\": \"{Bad}\"\n  }}\n}}\n", Bad },
        { "web.config", "<configuration>\n  <appSettings>\n    <add key=\"ApiUrl\" value=\"http://api.corp.io\" />\n  </appSettings>\n</configuration>\n", "value=\"http://api" },
        { "web.config", "<configuration>\n  <client>\n    <endpoint address=\"http://svc.corp.io/Orders.svc\" binding=\"basicHttpBinding\" />\n  </client>\n</configuration>\n", "address=" },
        { "NuGet.config", "<configuration>\n  <packageSources>\n    <add key=\"internal\" value=\"http://nuget.corp.io/v3/index.json\" />\n  </packageSources>\n</configuration>\n", "value=" },
        { "docker-compose.yml", "services:\n  web:\n    environment:\n      - Api__BaseUrl=http://api.corp.io\n", "http://api.corp.io" },
        { "openapi.yaml", "openapi: 3.0.1\nservers:\n  - url: ws://feed.corp.io\n", "ws://feed.corp.io" },
        { "appsettings.json", "{ \"Feeds\": { \"Mirror\": \"ftp://files.corp.io/drop\" } }", "ftp://files.corp.io" },
        { "appsettings.json", "{ \"Bus\": \"amqp://rabbit.corp.io/vh\" }", "amqp://rabbit.corp.io" },
        { "Chart.yaml", "apiVersion: v2\nname: orders\ndependencies:\n  - name: redis\n    repository: http://charts.corp.io/stable\n", "http://charts.corp.io" },
        { "values.yaml", "home: http://orders.corp.io\n", "http://orders.corp.io" },
    };

    public static TheoryData<string, string> Quiet() => new()
    {
        { "appsettings.json", """{ "Payments": { "BaseUrl": "https://payments.corp.io/api" } }""" },
        { "appsettings.json", """{ "Payments": { "BaseUrl": "http://localhost:5000/api" } }""" },
        { "appsettings.json", """{ "Payments": { "BaseUrl": "http://api.example.com/api" } }""" },
        { "appsettings.json", """{ "Payments": { "BaseUrl": "http://payments.svc.cluster.local" } }""" },
        { "docker-compose.yml", "services:\n  web:\n    environment:\n      - Api__BaseUrl=http://api:8080\n      - Seq__Url=http://seq\n" },
        { "docker-compose.yml", "services:\n  web:\n    environment:\n      - Redis__Url=redis://redis:6379\n" },
        { "appsettings.json", """{ "$schema": "http://json.schemastore.org/appsettings", "Name": "app" }""" },
        { "appsettings.json", """{ "Schema": "http://www.w3.org/2001/XMLSchema" }""" },
        { "nlog.config", "<nlog xmlns=\"http://www.nlog-project.org/schemas/NLog.xsd\" xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" xsi:schemaLocation=\"http://a.corp.io/x http://b.corp.io/y.xsd\" />\n" },
        { "app.config", "<configuration xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" xsi:noNamespaceSchemaLocation=\"http://schemas.corp.io/app.xsd\" />\n" },
        { "appsettings.json", """{ "Urls": "http://app.corp.io:5000" }""" },
        { "appsettings.json", """{ "Kestrel": { "Endpoints": { "Http": { "Url": "http://app.corp.io:5000" } } } }""" },
        { "docker-compose.yml", "services:\n  web:\n    environment:\n      - ASPNETCORE_URLS=http://+:80\n      - DOTNET_URLS=http://app.corp.io:80\n      - Kestrel__Endpoints__Http__Url=http://app.corp.io:5000\n" },
        { "appsettings.json", """{ "AllowedHosts": "*" }""" },
        { "appsettings.json", """{ "Urls": "http://0.0.0.0:5000;https://0.0.0.0:5001" }""" },
        { "appsettings.Development.json", BadSettings },
        { "docker-compose.Development.yml", "services:\n  web:\n    environment:\n      - Api__BaseUrl=http://api.corp.io\n" },
        { "Tests/Payments.Tests/appsettings.json", BadSettings },
        { "openapi.yaml", OpenApiDocs },
        { "Chart.yaml", "apiVersion: v2\nname: orders\nhome: http://orders.corp.io\nicon: http://cdn.corp.io/orders.png\nmaintainers:\n  - name: team\n    url: http://team.corp.io\n" },
    };

    [Theory]
    [MemberData(nameof(Reported))]
    public void A_clear_text_url_to_a_real_host_is_reported_at_its_value(string name, string text, string value)
    {
        var finding = Assert.Single(Run(name, text));

        Assert.Equal(Cleartext, finding.Check);
        Assert.Equal(ConfigText.PositionOf(text, value), (finding.Line, finding.Column));
    }

    [Theory]
    [MemberData(nameof(Quiet))]
    public void Local_hosts_listen_addresses_schemas_development_files_and_test_paths_stay_quiet(string name, string text)
    {
        Assert.Empty(Run(name, text));
    }

    [Fact]
    public void A_clear_text_url_is_reported_in_a_tracked_dot_env_file()
    {
        const string text = "ASPNETCORE_URLS=http://app.corp.io:80\nAPI_URL=http://api.corp.io\n";
        var path = Write(EnvFile, text);
        TestGit.Init(_dir);
        TestGit.Add(_dir, EnvFile);
        Assert.True(new ConfigLanguage().Matches(path));

        var finding = Assert.Single(Run(EnvFile, text));

        Assert.Equal((2, ConfigText.PositionOf(text, "http://api").Column), (finding.Line, finding.Column));
    }

    [Fact]
    public void A_development_file_still_reports_its_secrets()
    {
        var text = $$"""{ "GitHub": { "Token": "{{FakeSecrets.GitHub}}", "Api": "{{Bad}}" } }""";
        var language = new ConfigLanguage();
        var source = new SourceScan.LoadedSource(Write("appsettings.Development.json", text), new SourceFile("appsettings.Development.json", text));

        var findings = language.Execute([source], language.Checks, RunInputs.None).Findings;

        Assert.Equal(["config-hardcoded-secret"], findings.Select(finding => finding.Check));
    }

    private List<Finding> Run(string relative, string text)
    {
        var language = new ConfigLanguage();
        var source = new SourceScan.LoadedSource(Write(relative, text), new SourceFile(relative, text));
        var checks = language.Checks.Where(check => check.Id == Cleartext).ToList();
        return [.. language.Execute([source], checks, RunInputs.None).Findings];
    }

    private string Write(string relative, string text)
    {
        var path = Path.Combine(_dir, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
        return path;
    }
}
