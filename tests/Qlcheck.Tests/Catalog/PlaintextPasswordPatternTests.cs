using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class PlaintextPasswordPatternTests
{
    [Theory]
    [InlineData("byte[] M(string password) => SHA256.HashData(Encoding.UTF8.GetBytes(password));")]
    [InlineData("byte[] M(SHA256 sha, User user, string salt) => sha.ComputeHash(Encoding.UTF8.GetBytes(user.Password + salt));")]
    [InlineData("byte[] M(byte[] key, byte[] pwdBytes) => HMACSHA256.HashData(key, pwdBytes);")]
    [InlineData("byte[] M(string passphrase, string salt) => SHA512.HashData(Encoding.UTF8.GetBytes($\"{salt}:{passphrase}\"));")]
    [InlineData("byte[] M(User user) => MD5.HashData(Encoding.UTF8.GetBytes(user?.Password ?? string.Empty));")]
    [InlineData("bool M(HashAlgorithm hasher, byte[] password, byte[] hash) => hasher.TryComputeHash(password, hash, out _);")]
    public void Apply_reports_a_fast_hash_of_a_password(string member)
    {
        Assert.Single(Run(member));
    }

    [Theory]
    [InlineData("byte[] M(byte[] fileBytes) => SHA256.HashData(fileBytes);")]
    [InlineData("byte[] M(string passwordPolicy) => SHA256.HashData(Encoding.UTF8.GetBytes(passwordPolicy));")]
    [InlineData("byte[] M(SHA256 sha, byte[] passwordHash) => sha.ComputeHash(passwordHash);")]
    [InlineData("byte[] M(byte[] password) => Rfc2898DeriveBytes.Pbkdf2(password, RandomNumberGenerator.GetBytes(16), 600000, HashAlgorithmName.SHA256, 32);")]
    [InlineData("byte[] M(Widget w, byte[] password) => w.ComputeHash(password);")]
    public void Apply_ignores_other_hashes_and_slow_derivations(string member)
    {
        Assert.Empty(Run(member));
    }

    private static IReadOnlyList<Finding> Run(string member)
    {
        var ctx = MatchFixtures.Context($$"""
            using System.Security.Cryptography;
            using System.Text;

            class User
            {
                public string Password { get; set; } = "";
            }

            class Widget
            {
                public byte[] ComputeHash(byte[] data) => data;
            }

            class C
            {
                {{member}}
            }
            """);
        PlaintextPasswordPattern.Apply(ctx, MatchFixtures.Id);
        return ctx.Findings;
    }
}
