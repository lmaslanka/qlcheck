using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class PredictableRandomPatternTests
{
    [Theory]
    [InlineData("string NewToken() => new Random().Next().ToString(\"x\");", "returned by `NewToken`")]
    [InlineData("void M() { var resetToken = rng.Next(100000, 999999); }", "stored as `resetToken`")]
    [InlineData("void M() { var n = rng.Next(); var otp = n.ToString(\"D6\"); }", "stored as `otp`")]
    [InlineData("void M(byte[] salt) { rng.NextBytes(salt); }", "fills `salt`")]
    [InlineData("void M(byte[] salt) { rng.NextBytes(salt.AsSpan()); }", "fills `salt`")]
    [InlineData("void M() { var bytes = new byte[32]; rng.NextBytes(bytes); var token = Convert.ToBase64String(bytes); }", "stored as `token`")]
    [InlineData("void M(char[] alphabet) { var apiKey = new string(Random.Shared.GetItems(alphabet, 32)); }", "stored as `apiKey`")]
    [InlineData("void M(User user) { user.SessionId = rng.NextInt64(); }", "stored as `SessionId`")]
    [InlineData("void M() { var resetCode = $\"R-{rng.Next(1000)}\"; }", "stored as `resetCode`")]
    [InlineData("void M() { var pin = 1000 + rng.Next(9000); }", "stored as `pin`")]
    [InlineData("void M() { var nonce = string.Concat(\"n-\", rng.NextInt64()); }", "stored as `nonce`")]
    [InlineData("string GenerateToken() => new string(Enumerable.Range(0, 32).Select(_ => Chars[rng.Next(Chars.Length)]).ToArray());", "inside `GenerateToken`")]
    [InlineData("string NewToken() => new Dice().Next().ToString();", "returned by `NewToken`")]
    [InlineData("void M() { mailer.SetToken(rng.Next()); }", "stored as `token`")]
    [InlineData("void M() { mailer.SetToken(rng.Next().ToString(\"x\")); }", "stored as `token`")]
    [InlineData("void M() { var n = rng.Next(); mailer.SetToken(n); }", "stored as `token`")]
    [InlineData("string GenerateOtp() { var sb = new StringBuilder(); for (var i = 0; i < 6; i++) { sb.Append(rng.Next(10)); } return sb.ToString(); }", "inside `GenerateOtp`")]
    public void Apply_reports_random_where_its_value_must_not_be_guessed(string members, string detail)
    {
        var finding = Assert.Single(Run(members));

        Assert.Contains(detail, finding.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Apply_reports_on_the_call()
    {
        const string Member = "void M() { var resetToken = rng.Next(100000, 999999); }";
        var finding = Assert.Single(Run(Member));

        Assert.Equal(MatchFixtures.ColumnOfLast(Source(Member), "rng.Next("), finding.Column);
    }

    [Theory]
    [InlineData("void M() { var dice = rng.Next(1, 7); }")]
    [InlineData("async Task M() { await Task.Delay(rng.Next(100)); }")]
    [InlineData("void M(int[] playlist) { rng.Shuffle(playlist); }")]
    [InlineData("void M() { var tokenLength = rng.Next(16, 32); }")]
    [InlineData("void M() { var n = rng.Next(); var roll = n % 6; }")]
    [InlineData("string NewToken() => new Game.Random().Next().ToString();")]
    [InlineData("void M() { mailer.Send(rng.Next()); }")]
    [InlineData("TimeSpan GetTokenExpiryJitter() => TimeSpan.FromSeconds(rng.Next(0, 30));")]
    [InlineData("async Task RefreshTokenAsync() { await Task.Delay(rng.Next(100, 500)); }")]
    [InlineData("async Task RefreshTokenAsync() { Thread.Sleep(rng.Next(10)); await Task.Yield(); }")]
    [InlineData("async Task RefreshTokenAsync() { var delay = rng.Next(100); await Task.Delay(delay); }")]
    [InlineData("async Task RefreshTokenAsync() { if (rng.NextDouble() < 0.1) { } await Task.Yield(); }")]
    [InlineData("DateTime IssueToken(DateTime now) => now.AddSeconds(rng.Next(60));")]
    [InlineData("bool Check(int resetCode) => resetCode == rng.Next();")]
    [InlineData("bool CheckToken(string token) => token == rng.Next().ToString();")]
    [InlineData("bool Check(int resetCode) { var n = rng.Next(); return n == resetCode; }")]
    public void Apply_skips_random_for_other_values(string members)
    {
        Assert.Empty(Run(members));
    }

    [Theory]
    [InlineData("string NewToken() => new Random().Next().ToString(\"x\");")]
    [InlineData("void M(byte[] salt) { rng.NextBytes(salt); }")]
    public void Apply_skips_test_files(string members)
    {
        Assert.Empty(Run(members, "tests/TokenTests.cs"));
    }

    // `GetInt32` is .NET Core 3.0 and .NET Standard 2.1, `GetBytes(int)` .NET 6, `GetHexString` and `GetString` .NET 8
    // (plan 40): the message names those every target has, else `RandomNumberGenerator.Create()` and `GetBytes`.
    [Theory]
    [InlineData("netstandard2.0", "Use `RandomNumberGenerator.Create()` and `GetBytes`.")]
    [InlineData("net48", "Use `RandomNumberGenerator.Create()` and `GetBytes`.")]
    [InlineData("netstandard2.1", "Use `RandomNumberGenerator`: `GetInt32`.")]
    [InlineData("net5.0", "Use `RandomNumberGenerator`: `GetInt32`.")]
    [InlineData("net6.0", "Use `RandomNumberGenerator`: `GetInt32` or `GetBytes`.")]
    [InlineData("net6.0;net8.0", "Use `RandomNumberGenerator`: `GetInt32` or `GetBytes`.")]
    [InlineData("net8.0", null)]
    [InlineData("", null)]
    public void Apply_names_the_members_every_target_has(string tfms, string? advice)
    {
        var finding = Assert.Single(Run("void M() { var resetToken = rng.Next(100000, 999999); }", tfms: tfms));

        var expected = advice is null
            ? MatchFixtures.Message
            : MatchFixtures.CatalogMessage("unpredictable-random").Replace("Use `RandomNumberGenerator`: `GetInt32`, `GetBytes`, `GetHexString` or `GetString`.", advice, StringComparison.Ordinal);
        Assert.Equal($"{expected} The value is stored as `resetToken`.", finding.Message);
    }

    [Fact]
    public void The_composed_message_with_every_member_is_the_catalog_message()
    {
        Assert.Equal(MatchFixtures.CatalogMessage("unpredictable-random"), PredictableRandomPattern.Compose(["GetInt32", "GetBytes", "GetHexString", "GetString"]));
    }

    private static IReadOnlyList<Finding> Run(string members, string path = "Repo.cs", string tfms = "")
    {
        var ctx = MatchFixtures.Context(Source(members), path: path, targetFrameworks: tfms.Split(';', StringSplitOptions.RemoveEmptyEntries));
        PredictableRandomPattern.Apply(ctx, MatchFixtures.Id);
        return ctx.Findings;
    }

    private static string Source(string members) => $$"""
        using System;
        using System.Linq;
        using System.Text;
        using System.Threading;
        using System.Threading.Tasks;

        namespace Game
        {
            class Random { public int Next() => 4; }
        }

        class User { public long SessionId { get; set; } }

        class Dice : Random { public override int Next() => 4; }

        class Mailer
        {
            public void SetToken(int token) { }

            public void SetToken(string token) { }

            public void Send(int value) { }
        }

        class Tokens
        {
            private const string Chars = "abcdefghijklmnopqrstuvwxyz";

            private readonly Random rng = new Random(42);

            private readonly Mailer mailer = new Mailer();

            {{members}}
        }
        """;
}
