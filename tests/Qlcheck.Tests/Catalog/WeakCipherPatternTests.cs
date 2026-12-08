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

    private static IReadOnlyList<Finding> Run(string member)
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
            """);
        WeakCipherPattern.Apply(ctx, MatchFixtures.Id);
        return ctx.Findings;
    }
}
