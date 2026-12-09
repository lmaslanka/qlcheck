using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class PasswordSaltPatternTests
{
    [Theory]
    [InlineData("byte[] M(string pw) => Rfc2898DeriveBytes.Pbkdf2(pw, new byte[16], 600000, HashAlgorithmName.SHA256, 32);")]
    [InlineData("byte[] M(string pw) => Rfc2898DeriveBytes.Pbkdf2(pw, new byte[] { 1, 2, 3 }, 600000, HashAlgorithmName.SHA256, 32);")]
    [InlineData("byte[] M(string pw) => Rfc2898DeriveBytes.Pbkdf2(pw, new[] { (byte)1, (byte)2 }, 600000, HashAlgorithmName.SHA256, 32);")]
    [InlineData("byte[] M(string pw) { byte[] salt = [1, 2, 3]; return Rfc2898DeriveBytes.Pbkdf2(pw, salt, 600000, HashAlgorithmName.SHA256, 32); }")]
    [InlineData("object M(string pw) => new Rfc2898DeriveBytes(pw, [1, 2, 3], 600000, HashAlgorithmName.SHA256);")]
    [InlineData("byte[] M(string pw) => Rfc2898DeriveBytes.Pbkdf2(pw, \"salt\"u8, 600000, HashAlgorithmName.SHA256, 32);")]
    [InlineData("byte[] M(string pw) => Rfc2898DeriveBytes.Pbkdf2(pw, Encoding.UTF8.GetBytes(\"salt\"), 600000, HashAlgorithmName.SHA256, 32);")]
    [InlineData("byte[] M(string pw) => Rfc2898DeriveBytes.Pbkdf2(pw, Encoding.UTF8.GetBytes(SaltText), 600000, HashAlgorithmName.SHA256, 32);")]
    [InlineData("byte[] M(string pw) => Rfc2898DeriveBytes.Pbkdf2(pw, Convert.FromBase64String(\"c2FsdA==\"), 600000, HashAlgorithmName.SHA256, 32);")]
    [InlineData("byte[] M(string pw) => Rfc2898DeriveBytes.Pbkdf2(pw, Convert.FromHexString(\"00ff\"), 600000, HashAlgorithmName.SHA256, 32);")]
    [InlineData("byte[] M(string pw) => Rfc2898DeriveBytes.Pbkdf2(pw, FixedSalt, 600000, HashAlgorithmName.SHA256, 32);")]
    [InlineData("byte[] M(string pw) => Rfc2898DeriveBytes.Pbkdf2(pw, C.FixedSalt, 600000, HashAlgorithmName.SHA256, 32);")]
    [InlineData("byte[] M(string pw) => Rfc2898DeriveBytes.Pbkdf2(pw, InitializerSalt, 600000, HashAlgorithmName.SHA256, 32);")]
    [InlineData("byte[] M(string pw) { var salt = Encoding.UTF8.GetBytes(\"salt\"); return Rfc2898DeriveBytes.Pbkdf2(pw, salt, 600000, HashAlgorithmName.SHA256, 32); }")]
    [InlineData("byte[] M(string pw) { byte[] salt = { 1, 2, 3 }; return Rfc2898DeriveBytes.Pbkdf2(pw, salt, 600000, HashAlgorithmName.SHA256, 32); }")]
    [InlineData("byte[] M(string pw) => Rfc2898DeriveBytes.Pbkdf2(salt: new byte[16], password: pw, iterations: 600000, hashAlgorithm: HashAlgorithmName.SHA256, outputLength: 32);")]
    [InlineData("object M(string pw) => new Rfc2898DeriveBytes(pw, new byte[16], 600000, HashAlgorithmName.SHA256);")]
    [InlineData("byte[] M(string pw) { Span<byte> salt = stackalloc byte[16]; return Rfc2898DeriveBytes.Pbkdf2(pw, salt, 600000, HashAlgorithmName.SHA256, 32); }")]
    [InlineData("object M(byte[] pw) => new Rfc2898DeriveBytes(pw, FixedSalt, 600000, HashAlgorithmName.SHA256);")]
    [InlineData("byte[] M(string pw) => KeyDerivation.Pbkdf2(pw, new byte[16], KeyDerivationPrf.HMACSHA256, 600000, 32);")]
    public void Apply_reports_a_constant_salt(string member)
    {
        Assert.Single(Run(member));
    }

    [Theory]
    [InlineData("byte[] M(string pw) => Rfc2898DeriveBytes.Pbkdf2(pw, RandomNumberGenerator.GetBytes(16), 600000, HashAlgorithmName.SHA256, 32);")]
    [InlineData("byte[] M(string pw, byte[] salt) => Rfc2898DeriveBytes.Pbkdf2(pw, salt, 600000, HashAlgorithmName.SHA256, 32);")]
    [InlineData("byte[] M(string pw) => Rfc2898DeriveBytes.Pbkdf2(pw, _salt, 600000, HashAlgorithmName.SHA256, 32);")]
    [InlineData("byte[] M(string pw) => Rfc2898DeriveBytes.Pbkdf2(pw, FilledSalt, 600000, HashAlgorithmName.SHA256, 32);")]
    [InlineData("byte[] M(string pw) => Rfc2898DeriveBytes.Pbkdf2(salt: RandomNumberGenerator.GetBytes(16), password: pw, iterations: 600000, hashAlgorithm: HashAlgorithmName.SHA256, outputLength: 32);")]
    [InlineData("byte[] M(string pw) { var salt = new byte[16]; RandomNumberGenerator.Fill(salt); return Rfc2898DeriveBytes.Pbkdf2(pw, salt, 600000, HashAlgorithmName.SHA256, 32); }")]
    [InlineData("byte[] M(string pw) { var salt = new byte[16]; RandomNumberGenerator.Fill(salt.AsSpan()); return Rfc2898DeriveBytes.Pbkdf2(pw, salt, 600000, HashAlgorithmName.SHA256, 32); }")]
    [InlineData("byte[] M(string pw) { var salt = new byte[16]; salt[0] = Next(); return Rfc2898DeriveBytes.Pbkdf2(pw, salt, 600000, HashAlgorithmName.SHA256, 32); }")]
    [InlineData("object M(string pw) => new Rfc2898DeriveBytes(pw, 16, 600000, HashAlgorithmName.SHA256);")]
    [InlineData("byte[] M(string pw) => Encoding.UTF8.GetBytes(\"salt\");")]
    public void Apply_ignores_a_random_or_unknown_salt(string member)
    {
        Assert.Empty(Run(member));
    }

    [Fact]
    public void Apply_reports_on_the_salt_argument()
    {
        var finding = Assert.Single(Run("byte[] M(string pw) => Rfc2898DeriveBytes.Pbkdf2(pw, new byte[16], 600000, HashAlgorithmName.SHA256, 32);"));
        Assert.Equal(58, finding.Column);
    }

    private static IReadOnlyList<Finding> Run(string member)
    {
        var ctx = MatchFixtures.Context($$"""
            using System;
            using System.Security.Cryptography;
            using System.Text;
            using Microsoft.AspNetCore.Cryptography.KeyDerivation;

            namespace Microsoft.AspNetCore.Cryptography.KeyDerivation
            {
                public enum KeyDerivationPrf { HMACSHA256 }

                public static class KeyDerivation
                {
                    public static byte[] Pbkdf2(string password, byte[] salt, KeyDerivationPrf prf, int iterationCount, int numBytesRequested) => salt;
                }
            }

            class C
            {
                private const string SaltText = "salt";

                internal static readonly byte[] FixedSalt = new byte[] { 1, 2, 3 };

                private static readonly byte[] InitializerSalt = { 4, 5, 6 };

                private static readonly byte[] FilledSalt = new byte[16];

                private readonly byte[] _salt;

                static C() => RandomNumberGenerator.Fill(FilledSalt);

                C(byte[] salt) => _salt = salt;

                static byte Next() => 1;

                {{member}}
            }
            """);
        PasswordSaltPattern.Apply(ctx, MatchFixtures.Id);
        return ctx.Findings;
    }
}
