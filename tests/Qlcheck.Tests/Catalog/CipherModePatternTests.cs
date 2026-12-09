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

    // `AesGcm` is .NET Core 3.0 and .NET Standard 2.1, never .NET Framework (plan 40): below it the message and the ECB
    // detail name CBC with a random IV and an HMAC only.
    [Theory]
    [InlineData("netstandard2.0", true)]
    [InlineData("net48", true)]
    [InlineData("netstandard2.1", false)]
    [InlineData("netcoreapp3.0", false)]
    [InlineData("", false)]
    public void CipherMode_names_AesGcm_only_where_every_target_has_it(string tfms, bool older)
    {
        const string olderMessage = "Do not encrypt with ECB mode or with RSA PKCS#1 v1.5 padding. ECB turns equal blocks into equal ciphertext, so patterns in the data show through; PKCS#1 v1.5 encryption is open to padding-oracle attacks. Use CBC with a random IV and an HMAC, and `RSAEncryptionPadding.OaepSHA256`. Data already encrypted this way stays exposed until re-encrypted: tell the user.";
        const string olderEcb = "This is ECB mode: use `CipherMode.CBC` with a random IV and an HMAC.";
        const string ecb = "This is ECB mode: use `AesGcm`, or `CipherMode.CBC` with a random IV and an HMAC.";
        const string pkcs1 = "This is RSA encryption with PKCS#1 v1.5 padding: use `RSAEncryptionPadding.OaepSHA256`.";

        var (_, findings) = Run("aes.Mode = CipherMode.ECB; rsa.Encrypt(data, RSAEncryptionPadding.Pkcs1);", tfms);

        Assert.Equal(
            older ? [$"{olderMessage} {olderEcb}", $"{olderMessage} {pkcs1}"] : [$"{MatchFixtures.Message} {ecb}", $"{MatchFixtures.Message} {pkcs1}"],
            findings.Select(finding => finding.Message));
        Assert.Equal(
            olderMessage,
            MatchFixtures.CatalogMessage("secure-cipher-mode").Replace("Use `AesGcm` (or CBC with a random IV and an HMAC) and", "Use CBC with a random IV and an HMAC, and", StringComparison.Ordinal));
    }

    private static (string Source, IReadOnlyList<Finding> Findings) Run(string statement, string tfms = "")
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
        var ctx = MatchFixtures.Context(source, targetFrameworks: tfms.Split(';', StringSplitOptions.RemoveEmptyEntries));
        CryptoPatterns.CipherMode(ctx, MatchFixtures.Id);
        return (source, ctx.Findings);
    }
}
