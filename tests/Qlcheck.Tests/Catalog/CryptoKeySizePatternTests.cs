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

    // `RSA.Create(int)` is .NET Core 2.0, .NET Standard 2.1 and .NET Framework 4.7.2 (plan 40): below it the message
    // asks for a 3072-bit RSA key without naming the call.
    [Theory]
    [InlineData("netstandard2.0", true)]
    [InlineData("net471", true)]
    [InlineData("netstandard2.1", false)]
    [InlineData("net472", false)]
    [InlineData("", false)]
    public void KeySize_names_RSA_Create_of_a_size_only_where_every_target_has_it(string tfms, bool older)
    {
        const string olderMessage = "This key is too short to resist attack: RSA and DSA keys need at least 2048 bits, elliptic curves at least 224. Use a 3072-bit RSA key or `ECDsa.Create(ECCurve.NamedCurves.nistP256)`. Keys already issued at this size must be replaced: tell the user.";

        var finding = Assert.Single(Run("rsa.KeySize = 1024;", tfms).Findings);

        Assert.Equal($"{(older ? olderMessage : MatchFixtures.Message)} The RSA key of 1024 bits here is under the minimum of 2048.", finding.Message);
        Assert.Equal(olderMessage, MatchFixtures.CatalogMessage("strong-crypto-key").Replace("`RSA.Create(3072)`", "a 3072-bit RSA key", StringComparison.Ordinal));
    }

    private static (string Source, IReadOnlyList<Finding> Findings) Run(string statement, string tfms = "")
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
        var ctx = MatchFixtures.Context(source, targetFrameworks: tfms.Split(';', StringSplitOptions.RemoveEmptyEntries));
        CryptoPatterns.KeySize(ctx, MatchFixtures.Id);
        return (source, ctx.Findings);
    }
}
