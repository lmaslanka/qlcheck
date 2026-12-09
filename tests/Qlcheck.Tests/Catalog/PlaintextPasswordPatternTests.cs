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

    [Theory]
    [InlineData("void M(User user, string password) => user.Password = password;")]
    [InlineData("User M(LoginRequest request) => new User { PasswordHash = request.Password };")]
    [InlineData("void M(Admin admin, LoginRequest request) => admin.Password = request.Password;")]
    [InlineData("void M(User user, string newPassword) { user.Password = $\"{newPassword}\"; }")]
    public void Apply_reports_a_password_stored_on_an_entity(string member)
    {
        Assert.Single(Run(member));
    }

    [Theory]
    [InlineData("void M(LoginRequest dto, string password) => dto.Password = password;")]
    [InlineData("void M(SmtpOptions options, string password) => options.Password = password;")]
    [InlineData("void M(SqlConnectionStringBuilder builder, string password) => builder.Password = password;")]
    [InlineData("void M(User user, PasswordHasher hasher, string password) => user.PasswordHash = hasher.HashPassword(user, password);")]
    [InlineData("void M(User user, string password) => user.Name = password;")]
    [InlineData("void M(User user, string name) => user.Password = name;")]
    public void Apply_ignores_storage_that_is_not_a_plaintext_password_on_an_entity(string member)
    {
        Assert.Empty(Run(member));
    }

    [Fact]
    public void Apply_reports_storage_on_the_assignment()
    {
        var finding = Assert.Single(Run("void M(User user, string password) => user.Password = password;"));
        Assert.Equal(43, finding.Column);
    }

    private const string Pbkdf2Advice = "`Rfc2898DeriveBytes.Pbkdf2`";

    // `Rfc2898DeriveBytes.Pbkdf2` is .NET 6 and the constructor with a hash algorithm .NET Core 2.0, .NET Standard 2.1
    // and .NET Framework 4.7.2 (plan 40): below each the message names the next, down to the `KeyDerivation` package.
    [Theory]
    [InlineData("netstandard2.0", "`KeyDerivation.Pbkdf2` from the `Microsoft.AspNetCore.Cryptography.KeyDerivation` package")]
    [InlineData("net471", "`KeyDerivation.Pbkdf2` from the `Microsoft.AspNetCore.Cryptography.KeyDerivation` package")]
    [InlineData("netstandard2.1", "`new Rfc2898DeriveBytes(password, salt, 600000, HashAlgorithmName.SHA256)`")]
    [InlineData("net472", "`new Rfc2898DeriveBytes(password, salt, 600000, HashAlgorithmName.SHA256)`")]
    [InlineData("net5.0", "`new Rfc2898DeriveBytes(password, salt, 600000, HashAlgorithmName.SHA256)`")]
    [InlineData("net6.0", null)]
    [InlineData("", null)]
    public void Apply_names_the_newest_pbkdf2_every_target_has(string tfms, string? advice)
    {
        var findings = Run("byte[] M(string password) => SHA256.HashData(Encoding.UTF8.GetBytes(password)); void N(User user, string password) => user.Password = password;", tfms);

        var expected = advice is null ? MatchFixtures.Message : MatchFixtures.CatalogMessage("no-plaintext-password").Replace(Pbkdf2Advice, advice, StringComparison.Ordinal);
        Assert.Equal([expected, expected], findings.Select(finding => finding.Message));
    }

    [Fact]
    public void The_composed_message_with_every_api_is_the_catalog_message()
    {
        Assert.Equal(MatchFixtures.CatalogMessage("no-plaintext-password"), PlaintextPasswordPattern.Compose(pbkdf2: true, constructor: true));
        Assert.Contains(Pbkdf2Advice, PlaintextPasswordPattern.Compose(pbkdf2: true, constructor: false), StringComparison.Ordinal);
    }

    private static IReadOnlyList<Finding> Run(string member, string tfms = "")
    {
        var ctx = MatchFixtures.Context($$"""
            using System.Security.Cryptography;
            using System.Text;

            class User : Entity
            {
                public string Password { get; set; } = "";
            }

            class Widget
            {
                public byte[] ComputeHash(byte[] data) => data;
            }

            class Admin : User;

            class Entity
            {
                public string Name { get; set; } = "";

                public string PasswordHash { get; set; } = "";
            }

            class LoginRequest
            {
                public string Password { get; set; } = "";
            }

            class SmtpOptions
            {
                public string Password { get; set; } = "";
            }

            class SqlConnectionStringBuilder
            {
                public string Password { get; set; } = "";
            }

            class PasswordHasher
            {
                public string HashPassword(User user, string password) => password;
            }

            class AppDb : Microsoft.EntityFrameworkCore.DbContext
            {
                public Microsoft.EntityFrameworkCore.DbSet<User> Users { get; set; } = null!;
            }

            namespace Microsoft.EntityFrameworkCore
            {
                public class DbContext;

                public class DbSet<T>
                    where T : class;
            }

            class C
            {
                {{member}}
            }
            """,
            targetFrameworks: tfms.Split(';', StringSplitOptions.RemoveEmptyEntries));
        PlaintextPasswordPattern.Apply(ctx, MatchFixtures.Id);
        return ctx.Findings;
    }
}
