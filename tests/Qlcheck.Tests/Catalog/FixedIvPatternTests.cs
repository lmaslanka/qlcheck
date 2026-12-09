using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class FixedIvPatternTests
{
    [Theory]
    [InlineData("aes.IV = new byte[16];", "new byte[16]")]
    [InlineData("aes.IV = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16 };", "new byte[] { 1")]
    [InlineData("aes.IV = Encoding.UTF8.GetBytes(\"0123456789abcdef\");", "Encoding.UTF8.GetBytes")]
    [InlineData("var iv = new byte[16]; aes.IV = iv;", "iv;")]
    [InlineData("aes.IV = FixedIv;", "FixedIv;")]
    [InlineData("using var managed = new AesManaged { IV = new byte[16] };", "new byte[16]")]
    [InlineData("using var e = aes.CreateEncryptor(key, new byte[16]);", "new byte[16]")]
    [InlineData("var c = aes.EncryptCbc(data, FixedIv);", "FixedIv)")]
    [InlineData("var c = aes.EncryptCfb(data, iv: new byte[16]);", "new byte[16]")]
    [InlineData("Span<byte> iv = stackalloc byte[16]; var c = aes.EncryptCbc(data, iv);", "iv)")]
    [InlineData("var c = aes.EncryptCbc(data, stackalloc byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16 });", "stackalloc")]
    [InlineData("var c = aes.EncryptCbc(data, FixedIv.AsSpan());", "FixedIv.AsSpan()")]
    public void Apply_reports_a_fixed_iv_given_to_an_encrypting_cipher(string statement, string reported)
    {
        var (source, findings) = Run(statement);

        Assert.Equal(MatchFixtures.ColumnOfLast(source, reported), Assert.Single(findings).Column);
    }

    [Theory]
    [InlineData("aes.GenerateIV();")]
    [InlineData("aes.IV = RandomNumberGenerator.GetBytes(16);")]
    [InlineData("var iv = new byte[16]; RandomNumberGenerator.Fill(iv); aes.IV = iv;")]
    [InlineData("var iv = new byte[16]; RandomNumberGenerator.Fill(iv.AsSpan()); aes.IV = iv;")]
    [InlineData("var iv = new byte[16]; RandomNumberGenerator.Fill(iv.AsSpan(0, 8)); aes.IV = iv;")]
    [InlineData("var iv = new byte[16]; RandomNumberGenerator.Fill(iv[..8]); aes.IV = iv;")]
    [InlineData("var iv = new byte[16]; RandomNumberGenerator.Fill(iv.AsSpan().Slice(4)); var c = aes.EncryptCbc(data, iv.AsSpan());")]
    [InlineData("aes.IV = given;")]
    [InlineData("aes.IV = RandomIv;")]
    [InlineData("using var d = aes.CreateDecryptor(key, new byte[16]);")]
    [InlineData("var p = aes.DecryptCbc(data, new byte[16]);")]
    [InlineData("using var gcm = new AesGcm(key, 16); gcm.Encrypt(new byte[12], data, new byte[data.Length], new byte[16]);")]
    [InlineData("FixedIv[15]++; var c = aes.EncryptCbc(data, FixedIv);")]
    [InlineData("++FixedIv[^1]; var c = aes.EncryptCbc(data, FixedIv);")]
    [InlineData("var iv = new byte[16]; var s = iv.AsSpan(); RandomNumberGenerator.Fill(s); aes.IV = iv;")]
    [InlineData("var iv = new byte[16]; byte[] alias; alias = iv; RandomNumberGenerator.Fill(alias); aes.IV = iv;")]
    public void Apply_skips_random_given_and_decrypting_ivs_and_aead_nonces(string statement)
    {
        Assert.Empty(Run(statement).Findings);
    }

    // `RandomNumberGenerator.GetBytes(int)` is .NET 6 (plan 40): below it the message names `aes.GenerateIV()` only.
    [Theory]
    [InlineData("netstandard2.0", true)]
    [InlineData("net48", true)]
    [InlineData("net5.0", true)]
    [InlineData("net6.0", false)]
    [InlineData("", false)]
    public void Apply_names_GetBytes_of_a_length_only_where_every_target_has_it(string tfms, bool older)
    {
        const string olderMessage = "Do not encrypt with a fixed IV. Under the same key, equal messages then give equal ciphertext, and messages that start alike can be told apart. Generate a new IV for each message (`aes.GenerateIV()`) and store it with the ciphertext; it need not be secret.";

        var finding = Assert.Single(Run("aes.IV = new byte[16];", tfms).Findings);

        Assert.Equal(older ? olderMessage : MatchFixtures.Message, finding.Message);
        Assert.Equal(olderMessage, MatchFixtures.CatalogMessage("unpredictable-iv").Replace(" or `RandomNumberGenerator.GetBytes(16)`", string.Empty, StringComparison.Ordinal));
    }

    private static (string Source, IReadOnlyList<Finding> Findings) Run(string statement, string tfms = "")
    {
        var source = $$"""
            using System;
            using System.Security.Cryptography;
            using System.Text;

            #pragma warning disable SYSLIB0021
            class Sealer
            {
                private static readonly byte[] FixedIv = new byte[16];

                private static readonly byte[] RandomIv = RandomNumberGenerator.GetBytes(16);

                void Seal(Aes aes, byte[] key, byte[] data, byte[] given)
                {
                    {{statement}}
                }
            }
            """;
        var ctx = MatchFixtures.Context(source, targetFrameworks: tfms.Split(';', StringSplitOptions.RemoveEmptyEntries));
        CryptoPatterns.FixedIv(ctx, MatchFixtures.Id);
        return (source, ctx.Findings);
    }
}
