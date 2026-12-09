using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class CipherModePatternTests
{
    [Theory]
    [InlineData("aes.Mode = CipherMode.ECB;", "CipherMode.ECB")]
    [InlineData("Use(CipherMode.ECB);", "CipherMode.ECB")]
    [InlineData("var mode = CipherMode.ECB;", "CipherMode.ECB")]
    [InlineData("aes.EncryptEcb(data, PaddingMode.PKCS7);", "aes.EncryptEcb(data, PaddingMode.PKCS7)")]
    [InlineData("aes.DecryptEcb(data, PaddingMode.PKCS7);", "aes.DecryptEcb(data, PaddingMode.PKCS7)")]
    [InlineData("rsa.Encrypt(data, RSAEncryptionPadding.Pkcs1);", "RSAEncryptionPadding.Pkcs1")]
    [InlineData("rsa.Encrypt(padding: RSAEncryptionPadding.Pkcs1, data: data);", "RSAEncryptionPadding.Pkcs1")]
    [InlineData("csp.Encrypt(data, false);", "false")]
    [InlineData("csp.Encrypt(data, NoOaep);", "NoOaep)")]
    public void CipherMode_reports_ecb_and_pkcs1_encryption(string statement, string reported)
    {
        var (source, findings) = Run(statement);

        Assert.Equal(MatchFixtures.ColumnOfLast(source, reported), Assert.Single(findings).Column);
    }

    [Theory]
    [InlineData("aes.Mode = CipherMode.CBC;")]
    [InlineData("var ecb = aes.Mode == CipherMode.ECB;")]
    [InlineData("switch (aes.Mode) { case CipherMode.ECB: break; }")]
    [InlineData("rsa.Decrypt(data, RSAEncryptionPadding.Pkcs1);")]
    [InlineData("rsa.Encrypt(data, RSAEncryptionPadding.OaepSHA256);")]
    [InlineData("csp.Encrypt(data, true);")]
    [InlineData("aes.Padding = PaddingMode.None;")]
    public void CipherMode_skips_other_modes_reads_decryption_and_oaep(string statement)
    {
        Assert.Empty(Run(statement).Findings);
    }

    private static (string Source, IReadOnlyList<Finding> Findings) Run(string statement)
    {
        var source = $$"""
            using System.Security.Cryptography;

            class Cipher
            {
                private const bool NoOaep = false;

                void Encrypt(Aes aes, RSA rsa, RSACryptoServiceProvider csp, byte[] data)
                {
                    {{statement}}
                }

                static void Use(CipherMode mode) { }
            }
            """;
        var ctx = MatchFixtures.Context(source);
        CryptoPatterns.CipherMode(ctx, MatchFixtures.Id);
        return (source, ctx.Findings);
    }
}
