using Qlcheck.Languages;
using Qlcheck.Languages.Config;

namespace Qlcheck.Tests;

// The connection-string TLS rule (plan 42 D6-D9): `Encrypt=False` reports config-cleartext-protocol and
// `TrustServerCertificate=True` reports config-verify-server-certificate, at the entry, in a connection string to a
// real host. Local and single-label hosts, development files, test paths and prose stay quiet.
public sealed class ConfigConnectionRuleTests : IDisposable
{
    private const string Cleartext = "config-cleartext-protocol";

    private const string VerifyCertificate = "config-verify-server-certificate";

    private const string Settings = "appsettings.json";

    private const string Both = "Server=sql.corp.io;Database=orders;Encrypt=False;TrustServerCertificate=True";

    private readonly string _dir = Directory.CreateTempSubdirectory("qlcheck_connection_").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    public static TheoryData<string, string, string, string> Reported() => new()
    {
        { Settings, Orders("Server=sql.corp.io;Database=orders;Encrypt=Optional"), "Server=", Cleartext },
        { Settings, Orders("Data Source=sql.corp.io;Initial Catalog=orders;encrypt=no"), "Data Source=", Cleartext },
        { Settings, Orders("Host=pg.corp.io;Database=orders;Trust Server Certificate=yes"), "Host=", VerifyCertificate },
        {
            "web.config",
            "<configuration>\n  <connectionStrings>\n    <add name=\"Orders\" connectionString=\"Server=sql.corp.io;Database=orders;Encrypt=False\" />\n  </connectionStrings>\n</configuration>\n",
            "connectionString=",
            Cleartext
        },
        {
            "docker-compose.yml",
            "services:\n  web:\n    environment:\n      - ConnectionStrings__Orders=Server=tcp:sql.corp.io,1433;Database=orders;TrustServerCertificate=True\n",
            "Server=",
            VerifyCertificate
        },
    };

    public static TheoryData<string, string> Quiet() => new()
    {
        { Settings, Orders("Server=sql.corp.io;Database=orders;Encrypt=True;TrustServerCertificate=False") },
        { Settings, Orders("Server=localhost,1433;Database=orders;Encrypt=False;TrustServerCertificate=True") },
        { Settings, Orders(@"Server=(localdb)\\MSSQLLocalDB;Database=orders;TrustServerCertificate=True") },
        { Settings, Orders(@"Data Source=.\\SQLEXPRESS;Initial Catalog=orders;Encrypt=False") },
        { Settings, Orders("Server=(local);Database=orders;Encrypt=False") },
        { Settings, Orders("Server=tcp:127.0.0.1,1433;Database=orders;Encrypt=False") },
        { Settings, Orders("Server=db;Database=orders;Encrypt=False;TrustServerCertificate=True") },
        { "appsettings.Development.json", Orders(Both) },
        { "Tests/Orders.Tests/appsettings.json", Orders(Both) },
        { Settings, """{ "Help": "Set Encrypt=False; only on a trusted network" }""" },
        { Settings, """{ "Flags": "Encrypt=False;TrustServerCertificate=True" }""" },
    };

    [Fact]
    public void Both_downgrades_in_one_string_give_one_finding_per_check_at_the_value()
    {
        var text = Orders(Both);

        var findings = Run(Settings, text);

        Assert.Equal([Cleartext, VerifyCertificate], findings.Select(finding => finding.Check).Order(StringComparer.Ordinal));
        Assert.All(findings, finding => Assert.Equal(ConfigText.PositionOf(text, "Server="), (finding.Line, finding.Column)));
    }

    [Theory]
    [MemberData(nameof(Reported))]
    public void A_downgrade_to_a_real_host_is_reported_at_its_entry(string name, string text, string value, string check)
    {
        var finding = Assert.Single(Run(name, text));

        Assert.Equal(check, finding.Check);
        Assert.Equal(ConfigText.PositionOf(text, value), (finding.Line, finding.Column));
    }

    [Theory]
    [MemberData(nameof(Quiet))]
    public void Secure_local_single_label_development_test_and_prose_values_stay_quiet(string name, string text)
    {
        Assert.Empty(Run(name, text));
    }

    private static string Orders(string connection) => $$"""{ "ConnectionStrings": { "Orders": "{{connection}}" } }""";

    private List<Finding> Run(string relative, string text)
    {
        var path = Path.Combine(_dir, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
        var language = new ConfigLanguage();
        var source = new SourceScan.LoadedSource(path, new SourceFile(relative, text));
        var checks = language.Checks.Where(check => check.Id is Cleartext or VerifyCertificate).ToList();
        return [.. language.Execute([source], checks, RunInputs.None).Findings];
    }
}
