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

    private static IReadOnlyList<Finding> Run(string members, string path = "Repo.cs")
    {
        var ctx = MatchFixtures.Context(Source(members), path: path);
        PredictableRandomPattern.Apply(ctx, MatchFixtures.Id);
        return ctx.Findings;
    }

    private static string Source(string members) => $$"""
        using System;
        using System.Linq;
        using System.Threading.Tasks;

        namespace Game
        {
            class Random { public int Next() => 4; }
        }

        class User { public long SessionId { get; set; } }

        class Dice : Random { public override int Next() => 4; }

        class Tokens
        {
            private const string Chars = "abcdefghijklmnopqrstuvwxyz";

            private readonly Random rng = new Random(42);

            {{members}}
        }
        """;
}
