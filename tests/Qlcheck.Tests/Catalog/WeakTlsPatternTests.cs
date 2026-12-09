using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class WeakTlsPatternTests
{
    [Theory]
    [InlineData("handler.SslProtocols = SslProtocols.Tls11;", "SslProtocols.Tls11")]
    [InlineData("handler.SslProtocols = SslProtocols.Tls12 | SslProtocols.Tls11;", "SslProtocols.Tls11")]
    [InlineData("handler.SslProtocols = SslProtocols.Default;", "SslProtocols.Default")]
    [InlineData("ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls;", "SecurityProtocolType.Tls")]
    public void Apply_reports_a_weak_protocol_being_set(string statement, string reported)
    {
        var (source, findings) = Run(statement);

        Assert.Equal(MatchFixtures.ColumnOfLast(source, reported), Assert.Single(findings).Column);
    }

    [Theory]
    [InlineData("handler.SslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13;")]
    [InlineData("handler.SslProtocols = SslProtocols.None;")]
    [InlineData("ServicePointManager.SecurityProtocol = SecurityProtocolType.SystemDefault;")]
    [InlineData("var weak = handler.SslProtocols == SslProtocols.Tls;")]
    [InlineData("var weak = handler.SslProtocols.HasFlag(SslProtocols.Tls11);")]
    [InlineData("var mine = Mine.SslProtocols.Tls11;")]
    public void Apply_skips_strong_protocols_tests_and_other_enums(string statement)
    {
        Assert.Empty(Run(statement).Findings);
    }

    [Fact]
    public void Apply_skips_test_files()
    {
        Assert.Empty(Run("handler.SslProtocols = SslProtocols.Tls11;", "tests/ClientTests.cs").Findings);
    }

    // `SslProtocols.Tls13` is .NET Core 3.0 and .NET Framework 4.8, never .NET Standard; `SecurityProtocolType.SystemDefault`
    // .NET Core 2.0, .NET Standard 2.1 and .NET Framework 4.7 (plan 40): the message names each only where every target
    // has it.
    [Theory]
    [InlineData("netstandard2.0", "(`SslProtocols.None`), or allow only `SslProtocols.Tls12`.")]
    [InlineData("net462", "(`SslProtocols.None`), or allow only `SslProtocols.Tls12`.")]
    [InlineData("netstandard2.1", "(`SslProtocols.None`, `SecurityProtocolType.SystemDefault`), or allow only `SslProtocols.Tls12`.")]
    [InlineData("net47", "(`SslProtocols.None`, `SecurityProtocolType.SystemDefault`), or allow only `SslProtocols.Tls12`.")]
    [InlineData("net48", null)]
    [InlineData("netcoreapp3.0", null)]
    [InlineData("", null)]
    public void Apply_names_SystemDefault_and_Tls13_only_where_every_target_has_them(string tfms, string? advice)
    {
        var finding = Assert.Single(Run("handler.SslProtocols = SslProtocols.Tls11;", tfms: tfms).Findings);

        var expected = advice is null
            ? MatchFixtures.Message
            : MatchFixtures.CatalogMessage("no-weak-tls").Replace("(`SslProtocols.None`, `SecurityProtocolType.SystemDefault`), or allow only `SslProtocols.Tls12 | SslProtocols.Tls13`.", advice, StringComparison.Ordinal);
        Assert.Equal(expected, finding.Message);
    }

    [Fact]
    public void The_composed_message_with_every_api_is_the_catalog_message()
    {
        Assert.Equal(MatchFixtures.CatalogMessage("no-weak-tls"), WeakTlsPattern.Compose(systemDefault: true, tls13: true));
    }

    private static (string Source, IReadOnlyList<Finding> Findings) Run(string statement, string path = "Repo.cs", string tfms = "")
    {
        var source = $$"""
            #pragma warning disable SYSLIB0014, SYSLIB0039
            using System.Net;
            using System.Net.Http;
            using System.Security.Authentication;

            namespace Mine { enum SslProtocols { Tls11 } }

            class Client
            {
                void Configure(HttpClientHandler handler)
                {
                    {{statement}}
                }
            }
            """;
        var ctx = MatchFixtures.Context(source, path: path, targetFrameworks: tfms.Split(';', StringSplitOptions.RemoveEmptyEntries));
        WeakTlsPattern.Apply(ctx, MatchFixtures.Id);
        return (source, ctx.Findings);
    }
}
