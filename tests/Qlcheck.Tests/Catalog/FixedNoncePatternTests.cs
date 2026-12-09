using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class FixedNoncePatternTests
{
    private const string FixedDetail = "This nonce is fixed";

    private const string OnceDetail = "generated once and reused for every message";

    private const string Use = "gcm.Encrypt(_nonce, data, cipher, tag);";

    [Theory]
    [InlineData("gcm.Encrypt(new byte[12], data, cipher, tag);", "new byte[12]")]
    [InlineData("ccm.Encrypt(new byte[12], data, cipher, tag);", "new byte[12]")]
    [InlineData("chacha.Encrypt(new byte[12], data, cipher, tag);", "new byte[12]")]
    [InlineData("gcm.Encrypt(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12 }, data, cipher, tag, null);", "new byte[] { 1")]
    [InlineData("gcm.Encrypt(stackalloc byte[12], data, cipher, tag);", "stackalloc")]
    [InlineData("Span<byte> nonce = stackalloc byte[12]; gcm.Encrypt(nonce, data, cipher, tag);", "nonce,")]
    [InlineData("gcm.Encrypt(plaintext: data, ciphertext: cipher, tag: tag, nonce: FixedNonce);", "FixedNonce)")]
    [InlineData("var nonce = new byte[12]; gcm.Encrypt(nonce, data, cipher, tag);", "nonce,")]
    [InlineData("gcm.Encrypt(FixedNonce, data, cipher, tag);", "FixedNonce,")]
    [InlineData("gcm.Encrypt(FixedNonce.AsSpan(), data, cipher, tag);", "FixedNonce.AsSpan()")]
    public void FixedNonce_reports_a_fixed_nonce_given_to_an_aead_encrypt(string statement, string reported)
    {
        var (source, findings) = Run(statement);

        var finding = Assert.Single(findings);
        Assert.Equal(MatchFixtures.ColumnOfLast(source, reported), finding.Column);
        Assert.Contains(FixedDetail, finding.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("gcm.Encrypt(RandomNumberGenerator.GetBytes(12), data, cipher, tag);")]
    [InlineData("var nonce = new byte[12]; RandomNumberGenerator.Fill(nonce); gcm.Encrypt(nonce, data, cipher, tag);")]
    [InlineData("var nonce = new byte[12]; BinaryPrimitives.WriteInt64BigEndian(nonce.AsSpan(4), counter); gcm.Encrypt(nonce, data, cipher, tag);")]
    [InlineData("Span<byte> nonce = stackalloc byte[12]; BinaryPrimitives.WriteInt64BigEndian(nonce[4..], counter); gcm.Encrypt(nonce, data, cipher, tag);")]
    [InlineData("var nonce = new byte[12]; nonce[11] = (byte)counter; gcm.Encrypt(nonce, data, cipher, tag);")]
    [InlineData("gcm.Encrypt(given, data, cipher, tag);")]
    [InlineData("gcm.Decrypt(new byte[12], cipher, tag, data);")]
    [InlineData("aes.IV = new byte[16];")]
    public void FixedNonce_skips_fresh_counter_given_and_decrypting_nonces(string statement)
    {
        Assert.Empty(Run(statement).Findings);
    }

    [Theory]
    [InlineData("private readonly byte[] _nonce = RandomNumberGenerator.GetBytes(12);", 1)]
    [InlineData("private static readonly byte[] _nonce = RandomNumberGenerator.GetBytes(12);", 1)]
    [InlineData("private readonly byte[] _nonce = new byte[12];", 1)]
    [InlineData("private readonly byte[] _nonce = RandomNumberGenerator.GetBytes(12); void Other(AesGcm gcm, byte[] data, byte[] cipher, byte[] tag) => gcm.Encrypt(_nonce, data, cipher, tag);", 2)]
    public void FixedNonce_reports_a_nonce_generated_once_in_a_readonly_field(string members, int count)
    {
        var (source, findings) = Run(Use, members);

        Assert.Equal(count, findings.Count);
        Assert.Equal(MatchFixtures.ColumnOfLast(source, "_nonce,"), findings[^1].Column);
        Assert.All(findings, finding => Assert.Contains(OnceDetail, finding.Message, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("private readonly byte[] _nonce = RandomNumberGenerator.GetBytes(12); void Refresh() => RandomNumberGenerator.Fill(_nonce);")]
    [InlineData("private byte[] _nonce = RandomNumberGenerator.GetBytes(12);")]
    [InlineData("private readonly byte[] _nonce; Sealer(byte[] nonce) => _nonce = nonce;")]
    [InlineData("private readonly byte[] _nonce = RandomNumberGenerator.GetBytes(12); Sealer() => _nonce = RandomNumberGenerator.GetBytes(12);")]
    public void FixedNonce_skips_a_field_nonce_written_elsewhere_or_not_readonly(string members)
    {
        Assert.Empty(Run(Use, members).Findings);
    }

    // Plan 41 D7: an element incremented or decremented is a counter, not a fixed value.
    [Theory]
    [InlineData("Counted[11]++;")]
    [InlineData("++Counted[^1];")]
    [InlineData("Counted[11]--;")]
    [InlineData("--Counted[^1];")]
    public void FixedNonce_skips_a_nonce_whose_element_is_incremented(string increment)
    {
        const string Members = "private static readonly byte[] Counted = new byte[12];";

        Assert.Empty(Run($"{increment} gcm.Encrypt(Counted, data, cipher, tag);", Members).Findings);
    }

    private static (string Source, IReadOnlyList<Finding> Findings) Run(string statement, string members = "")
    {
        var source = $$"""
            using System;
            using System.Buffers.Binary;
            using System.Security.Cryptography;

            class Sealer
            {
                private static readonly byte[] FixedNonce = new byte[12];

                {{members}}

                void Seal(AesGcm gcm, AesCcm ccm, ChaCha20Poly1305 chacha, Aes aes, byte[] data, byte[] cipher, byte[] tag, byte[] given, long counter)
                {
                    {{statement}}
                }
            }
            """;
        var ctx = MatchFixtures.Context(source);
        CryptoPatterns.FixedNonce(ctx, MatchFixtures.Id);
        return (source, ctx.Findings);
    }
}
