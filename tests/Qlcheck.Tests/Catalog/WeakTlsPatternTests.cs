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

    private static (string Source, IReadOnlyList<Finding> Findings) Run(string statement, string path = "Repo.cs")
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
        var ctx = MatchFixtures.Context(source, path: path);
        WeakTlsPattern.Apply(ctx, MatchFixtures.Id);
        return (source, ctx.Findings);
    }
}
