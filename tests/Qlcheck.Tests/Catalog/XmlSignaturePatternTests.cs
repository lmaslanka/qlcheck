using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class XmlSignaturePatternTests
{
    private const string Ignored = "result is ignored";

    private const string Stubs = """
        namespace System.Security.Cryptography.X509Certificates { public class X509Certificate2 { } }

        namespace System.Security.Cryptography.Xml
        {
            public class SignedXml
            {
                public bool CheckSignature() => true;
                public bool CheckSignature(System.Security.Cryptography.AsymmetricAlgorithm key) => true;
                public bool CheckSignature(System.Security.Cryptography.X509Certificates.X509Certificate2 certificate, bool verifySignatureOnly) => true;
                public bool CheckSignatureReturningKey(out System.Security.Cryptography.AsymmetricAlgorithm? signingKey) { signingKey = null; return true; }
            }
        }
        """;

    [Theory]
    [InlineData("if (signed.CheckSignature()) { }", "signed.CheckSignature()")]
    [InlineData("if (withId.CheckSignature()) { }", "withId.CheckSignature()")]
    public void Apply_reports_a_check_against_the_documents_own_key(string statement, string reported)
    {
        var (source, findings) = Run(statement);

        var finding = Assert.Single(findings);
        Assert.Equal(MatchFixtures.ColumnOfLast(source, reported), finding.Column);
        Assert.DoesNotContain(Ignored, finding.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("signed.CheckSignature(cert, true);", "signed.CheckSignature(cert, true)")]
    [InlineData("signed.CheckSignature();", "signed.CheckSignature()")]
    public void Apply_reports_an_ignored_result_with_its_detail(string statement, string reported)
    {
        var (source, findings) = Run(statement);

        var finding = Assert.Single(findings);
        Assert.Equal(MatchFixtures.ColumnOfLast(source, reported), finding.Column);
        Assert.Contains(Ignored, finding.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("if (signed.CheckSignature(cert, true)) { }")]
    [InlineData("if (signed.CheckSignature(key)) { }")]
    [InlineData("if (signed.CheckSignatureReturningKey(out var used)) { }")]
    [InlineData("if (mine.CheckSignature()) { }")]
    [InlineData("mine.CheckSignature();")]
    public void Apply_skips_trusted_keys_returned_keys_and_user_types(string statement)
    {
        Assert.Empty(Run(statement).Findings);
    }

    private static (string Source, IReadOnlyList<Finding> Findings) Run(string statement)
    {
        var source = $$"""
            using System.Security.Cryptography;
            using System.Security.Cryptography.X509Certificates;
            using System.Security.Cryptography.Xml;

            class SignedXmlWithId : SignedXml { }

            class MySignature { public bool CheckSignature() => true; }

            class Verifier
            {
                void Verify(SignedXml signed, SignedXmlWithId withId, MySignature mine, X509Certificate2 cert, AsymmetricAlgorithm key)
                {
                    {{statement}}
                }
            }

            {{Stubs}}
            """;
        var ctx = MatchFixtures.Context(source);
        CryptoPatterns.XmlSignature(ctx, MatchFixtures.Id);
        return (source, ctx.Findings);
    }
}
