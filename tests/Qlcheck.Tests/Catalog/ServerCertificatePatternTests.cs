using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class ServerCertificatePatternTests
{
    [Theory]
    [InlineData("handler.ServerCertificateCustomValidationCallback = (m, c, ch, e) => true;", "handler.ServerCertificateCustomValidationCallback")]
    [InlineData("handler.ServerCertificateCustomValidationCallback = (m, c, ch, e) => { if (c is null) { return true; } return true; };", "handler.ServerCertificateCustomValidationCallback")]
    [InlineData("ServicePointManager.ServerCertificateValidationCallback += delegate { return true; };", "ServicePointManager.ServerCertificateValidationCallback")]
    [InlineData("handler.ServerCertificateCustomValidationCallback = AcceptAll;", "handler.ServerCertificateCustomValidationCallback")]
    [InlineData("var ssl = new SslStream(stream, false, (a, b, c, d) => true);", "(a, b, c, d) => true")]
    [InlineData("var options = new SslClientAuthenticationOptions { RemoteCertificateValidationCallback = (a, b, c, d) => true };", "RemoteCertificateValidationCallback =")]
    [InlineData("handler.ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator;", "HttpClientHandler.DangerousAcceptAnyServerCertificateValidator")]
    public void Apply_reports_a_callback_that_accepts_every_certificate(string statement, string reported)
    {
        var (source, findings) = Run(statement);

        Assert.Equal(MatchFixtures.ColumnOfLast(source, reported), Assert.Single(findings).Column);
    }

    [Theory]
    [InlineData("handler.ServerCertificateCustomValidationCallback = (m, c, ch, e) => e == SslPolicyErrors.None;")]
    [InlineData("handler.ServerCertificateCustomValidationCallback = (m, c, ch, e) => c?.Thumbprint == \"AB12\";")]
    [InlineData("handler.ServerCertificateCustomValidationCallback = (m, c, ch, e) => { if (c is null) { throw new InvalidOperationException(); } return true; };")]
    [InlineData("handler.ServerCertificateCustomValidationCallback = Pinned;")]
    [InlineData("Func<HttpRequestMessage, X509Certificate2?, X509Chain?, SslPolicyErrors, bool> f = (m, c, ch, e) => true;")]
    public void Apply_skips_callbacks_that_check_and_other_delegates(string statement)
    {
        Assert.Empty(Run(statement).Findings);
    }

    [Fact]
    public void Apply_skips_test_files()
    {
        Assert.Empty(Run("handler.ServerCertificateCustomValidationCallback = (m, c, ch, e) => true;", "tests/ApiTests.cs").Findings);
    }

    private static (string Source, IReadOnlyList<Finding> Findings) Run(string statement, string path = "Repo.cs")
    {
        var source = $$"""
            #pragma warning disable SYSLIB0014
            using System;
            using System.IO;
            using System.Net;
            using System.Net.Http;
            using System.Net.Security;
            using System.Security.Cryptography.X509Certificates;

            class Client
            {
                static bool AcceptAll(HttpRequestMessage m, X509Certificate2? c, X509Chain? ch, SslPolicyErrors e) => true;

                static bool Pinned(HttpRequestMessage m, X509Certificate2? c, X509Chain? ch, SslPolicyErrors e) => c?.Thumbprint == "AB12";

                void Configure(HttpClientHandler handler, Stream stream)
                {
                    {{statement}}
                }
            }
            """;
        var ctx = MatchFixtures.Context(source, path: path);
        ServerCertificatePattern.Apply(ctx, MatchFixtures.Id);
        return (source, ctx.Findings);
    }
}
