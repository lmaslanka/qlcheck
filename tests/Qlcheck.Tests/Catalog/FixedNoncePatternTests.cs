using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class FixedNoncePatternTests
{
    private const string FixedDetail = "This nonce is fixed";

    private const string OnceDetail = "generated once and reused for every message";

    private const string LoopDetail = "made once before the loop and reused for every message the loop encrypts";

    private const string Random = "var nonce = RandomNumberGenerator.GetBytes(12); ";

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

    // Plan 41 D5: a local or parameter made before a loop and given to every pass's Encrypt.
    [Theory]
    [InlineData(Random + "foreach (var m in msgs) gcm.Encrypt(nonce, m, cipher, tag);", "nonce, m")]
    [InlineData("for (var i = 0; i < msgs.Count; i++) { gcm.Encrypt(given, msgs[i], cipher, tag); }", "given, msgs")]
    [InlineData("var nonce = new byte[12]; RandomNumberGenerator.Fill(nonce); var i = 0; while (i < msgs.Count) { gcm.Encrypt(nonce, msgs[i], cipher, tag); i++; }", "nonce, msgs")]
    [InlineData(Random + "var i = 0; do { gcm.Encrypt(nonce, msgs[i++], cipher, tag); } while (i < msgs.Count);", "nonce, msgs")]
    [InlineData(Random + "for (var r = 0; r < 2; r++) { foreach (var m in msgs) { gcm.Encrypt(nonce, m, cipher, tag); } }", "nonce, m")]
    [InlineData(Random + "foreach (var m in msgs) gcm.Encrypt(nonce.AsSpan(), m, cipher, tag);", "nonce.AsSpan()")]
    [InlineData(Random + "await foreach (var m in stream) gcm.Encrypt(nonce, m, cipher, tag);", "nonce, m")]
    [InlineData("for (var nonce = RandomNumberGenerator.GetBytes(12); counter < 9; counter++) { gcm.Encrypt(nonce, data, cipher, tag); }", "nonce, data")]
    public void FixedNonce_reports_a_nonce_reused_across_a_loop(string statement, string reported)
    {
        var (source, findings) = Run(statement);

        var finding = Assert.Single(findings);
        Assert.Equal(MatchFixtures.ColumnOfLast(source, reported), finding.Column);
        Assert.Contains(LoopDetail, finding.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void FixedNonce_reports_a_fixed_nonce_in_a_loop_once_as_fixed()
    {
        var finding = Assert.Single(Run("var nonce = new byte[12]; foreach (var m in msgs) gcm.Encrypt(nonce, m, cipher, tag);").Findings);

        Assert.Contains(FixedDetail, finding.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("var nonce = new byte[12]; foreach (var m in msgs) { RandomNumberGenerator.Fill(nonce); gcm.Encrypt(nonce, m, cipher, tag); }")]
    [InlineData(Random + "foreach (var m in msgs) { BinaryPrimitives.WriteInt64BigEndian(nonce.AsSpan(4), counter++); gcm.Encrypt(nonce, m, cipher, tag); }")]
    [InlineData(Random + "foreach (var m in msgs) { nonce[^1]++; gcm.Encrypt(nonce, m, cipher, tag); }")]
    [InlineData(Random + "for (var i = 0; i < msgs.Count; nonce[^1]++, i++) { gcm.Encrypt(nonce, msgs[i], cipher, tag); }")]
    [InlineData(Random + "while (counter-- > 0) { nonce = RandomNumberGenerator.GetBytes(12); gcm.Encrypt(nonce, data, cipher, tag); }")]
    [InlineData("foreach (var m in msgs) { var nonce = RandomNumberGenerator.GetBytes(12); gcm.Encrypt(nonce, m, cipher, tag); }")]
    [InlineData("foreach (var nonce in keys) { gcm.Encrypt(nonce, data, cipher, tag); }")]
    [InlineData(Random + "foreach (var key in keys) { using var g = new AesGcm(key, 16); g.Encrypt(nonce, data, cipher, tag); }")]
    [InlineData(Random + "foreach (var key in keys) { new AesGcm(key, 16).Encrypt(nonce, data, cipher, tag); }")]
    [InlineData(Random + "foreach (var key in keys) { gcm = new AesGcm(key, 16); gcm.Encrypt(nonce, data, cipher, tag); }")]
    [InlineData(Random + "foreach (var m in msgs) gcm.Decrypt(nonce, m, tag, data);")]
    [InlineData(Random + "msgs.ForEach(m => gcm.Encrypt(nonce, m, cipher, tag));")]
    [InlineData(Random + "foreach (var m in msgs) { Action a = () => gcm.Encrypt(nonce, m, cipher, tag); a(); }")]
    [InlineData(Random + "var tail = nonce.AsSpan(4); foreach (var m in msgs) { BinaryPrimitives.WriteInt64BigEndian(tail, counter++); gcm.Encrypt(nonce, m, cipher, tag); }")]
    [InlineData(Random + "gcm.Encrypt(nonce, data, cipher, tag); foreach (var m in msgs) { }")]
    public void FixedNonce_skips_a_nonce_made_or_changed_in_the_loop_or_not_in_one(string statement)
    {
        Assert.Empty(Run(statement).Findings);
    }

    [Fact]
    public void FixedNonce_skips_a_field_nonce_in_a_loop()
    {
        const string Members = "private byte[] _nonce = RandomNumberGenerator.GetBytes(12);";

        Assert.Empty(Run("foreach (var m in msgs) gcm.Encrypt(_nonce, m, cipher, tag);", Members).Findings);
    }

    private static (string Source, IReadOnlyList<Finding> Findings) Run(string statement, string members = "")
    {
        var source = $$"""
            using System;
            using System.Buffers.Binary;
            using System.Collections.Generic;
            using System.Security.Cryptography;

            class Sealer
            {
                private static readonly byte[] FixedNonce = new byte[12];

                {{members}}

                async void Seal(
                    AesGcm gcm, AesCcm ccm, ChaCha20Poly1305 chacha, Aes aes, byte[] data, byte[] cipher, byte[] tag, byte[] given, long counter,
                    List<byte[]> msgs, List<byte[]> keys, IAsyncEnumerable<byte[]> stream)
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
