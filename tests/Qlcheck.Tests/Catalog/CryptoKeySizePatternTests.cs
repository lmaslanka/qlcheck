using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class CryptoKeySizePatternTests
{
    [Theory]
    [InlineData("using var k = RSA.Create(1024);", "1024", "RSA key of 1024 bits")]
    [InlineData("using var k = new RSACryptoServiceProvider(1024);", "1024", "RSA key of 1024 bits")]
    [InlineData("using var k = new DSACng(1024);", "1024", "DSA key of 1024 bits")]
    [InlineData("rsa.KeySize = 1024;", "1024", "RSA key of 1024 bits")]
    [InlineData("using var k = new RSAOpenSsl { KeySize = 1536 };", "1536", "RSA key of 1536 bits")]
    [InlineData("using var k = RSA.Create(Bits);", "Bits)", "RSA key of 1024 bits")]
    [InlineData("using var k = new ECDsaCng(192);", "192", "elliptic-curve key of 192 bits")]
    [InlineData("using var k = ECDsa.Create(ECCurve.NamedCurves.brainpoolP192r1);", "ECCurve.NamedCurves.brainpoolP192r1", "elliptic-curve key of 192 bits")]
    [InlineData("var c = ECCurve.CreateFromFriendlyName(\"nistP192\");", "ECCurve.CreateFromFriendlyName", "elliptic-curve key of 192 bits")]
    [InlineData("var c = ECCurve.CreateFromFriendlyName(\"SECP160R1\");", "ECCurve.CreateFromFriendlyName", "elliptic-curve key of 160 bits")]
    public void KeySize_reports_a_short_key_with_its_family_and_size(string statement, string reported, string detail)
    {
        var (source, findings) = Run(statement);

        var finding = Assert.Single(findings);
        Assert.Equal(MatchFixtures.ColumnOfLast(source, reported), finding.Column);
        Assert.Contains(detail, finding.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("using var k = RSA.Create(2048);")]
    [InlineData("using var k = RSA.Create();")]
    [InlineData("using var k = new RSACryptoServiceProvider();")]
    [InlineData("using var k = RSA.Create(bits);")]
    [InlineData("using var k = ECDsa.Create(ECCurve.NamedCurves.nistP256);")]
    [InlineData("using var k = ECDsa.Create(ECCurve.NamedCurves.brainpoolP224r1);")]
    [InlineData("any.KeySize = 1024;")]
    [InlineData("using var a = Aes.Create(); a.KeySize = 128;")]
    public void KeySize_skips_large_default_unknown_and_other_family_sizes(string statement)
    {
        Assert.Empty(Run(statement).Findings);
    }

    private static (string Source, IReadOnlyList<Finding> Findings) Run(string statement)
    {
        var source = $$"""
            using System.Security.Cryptography;

            class KeyMaker
            {
                private const int Bits = 1024;

                void Make(RSA rsa, AsymmetricAlgorithm any, int bits)
                {
                    {{statement}}
                }
            }
            """;
        var ctx = MatchFixtures.Context(source);
        CryptoPatterns.KeySize(ctx, MatchFixtures.Id);
        return (source, ctx.Findings);
    }
}
