using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class WeakCipherPatternTests
{
    [Theory]
    [InlineData("object M() => DES.Create();")]
    [InlineData("object M() => TripleDES.Create();")]
    [InlineData("object M() => RC2.Create();")]
    [InlineData("object M() => DES.Create(\"DES\");")]
    [InlineData("object M() => DESCryptoServiceProvider.Create();")]
    [InlineData("object M() => new DESCryptoServiceProvider();")]
    [InlineData("object M() => new TripleDESCryptoServiceProvider();")]
    [InlineData("object M() => new RC2CryptoServiceProvider();")]
    [InlineData("TripleDES M() => new TripleDESCng();")]
    [InlineData("object M() => SymmetricAlgorithm.Create(\"3DES\");")]
    [InlineData("object M() => CryptoConfig.CreateFromName(\"triple des\");")]
    [InlineData("object M() => CryptoConfig.CreateFromName(Name);")]
    [InlineData("object M() => System.Security.Cryptography.DES.Create();")]
    public void Apply_reports_a_weak_cipher(string member)
    {
        Assert.Single(Run(member));
    }

    [Theory]
    [InlineData("object M() => Aes.Create();")]
    [InlineData("object M(byte[] key) => new AesGcm(key, 16);")]
    [InlineData("object M() => MD5.Create();")]
    [InlineData("object M() => SymmetricAlgorithm.Create(\"AES\");")]
    [InlineData("object M(string name) => CryptoConfig.CreateFromName(name);")]
    [InlineData("object M() => Legacy.DES.Create();")]
    public void Apply_skips_other_algorithms_variable_names_and_user_types(string member)
    {
        Assert.Empty(Run(member));
    }

    // `AesGcm` is .NET Core 3.0 and .NET Standard 2.1, never .NET Framework (plan 40): below it the message names
    // `Aes.Create()` only.
    [Theory]
    [InlineData("netstandard2.0", true)]
    [InlineData("net48", true)]
    [InlineData("netstandard2.1", false)]
    [InlineData("", false)]
    public void Apply_names_AesGcm_only_where_every_target_has_it(string tfms, bool older)
    {
        const string olderMessage = "DES, 3DES (`TripleDES`) and RC2 are broken or deprecated ciphers. Use AES: `Aes.Create()`. If a protocol or existing data requires this cipher, tell the user; once they confirm, add `// qlcheck-ignore: robust-cipher checked-on:<YYYY-MM-DD>` on this line or the line above.";

        var finding = Assert.Single(Run("object M() => DES.Create();", tfms));

        Assert.Equal(older ? olderMessage : MatchFixtures.Message, finding.Message);
        Assert.Equal(olderMessage, MatchFixtures.CatalogMessage("robust-cipher").Replace(", or `AesGcm` for authenticated encryption", string.Empty, StringComparison.Ordinal));
    }

    private static IReadOnlyList<Finding> Run(string member, string tfms = "")
    {
        var ctx = MatchFixtures.Context($$"""
            using System.Security.Cryptography;

            namespace Legacy
            {
                class DES
                {
                    public static DES Create() => new();
                }
            }

            class C
            {
                private const string Name = "RC2";

                {{member}}
            }
            """,
            targetFrameworks: tfms.Split(';', StringSplitOptions.RemoveEmptyEntries));
        WeakCipherPattern.Apply(ctx, MatchFixtures.Id);
        return ctx.Findings;
    }
}
