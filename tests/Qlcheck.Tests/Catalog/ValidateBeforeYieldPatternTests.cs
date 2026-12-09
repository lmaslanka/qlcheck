using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class ValidateBeforeYieldPatternTests
{
    [Theory]
    [InlineData("public IEnumerable<int> Take(int n) { if (n < 0) throw new ArgumentOutOfRangeException(nameof(n)); for (var i = 0; i < n; i++) yield return i; }", "if (n < 0)")]
    [InlineData("public IEnumerable<int> Take(string s) { ArgumentNullException.ThrowIfNull(s); yield return s.Length; }", "ArgumentNullException.ThrowIfNull")]
    [InlineData("protected IEnumerable<int> Take(int n) { ArgumentOutOfRangeException.ThrowIfNegative(n); yield return n; }", "ArgumentOutOfRangeException.ThrowIfNegative")]
    [InlineData("public IEnumerable<string> Take(string? s) { _name = s ?? throw new ArgumentNullException(nameof(s)); yield return _name; }", "_name = s")]
    [InlineData("public async IAsyncEnumerable<int> TakeAsync(int n) { if (n < 0) { throw new ArgumentException(\"n\"); } await Task.Yield(); yield return n; }", "if (n < 0)")]
    [InlineData("protected internal IEnumerable<int> Take(int n) { if (n < 0) throw new ArgumentOutOfRangeException(nameof(n)); yield break; }", "if (n < 0)")]
    public void Apply_reports_a_guard_before_the_first_yield(string member, string reported)
    {
        var (source, findings) = Run(member);

        Assert.Equal(MatchFixtures.ColumnOfLast(source, reported), Assert.Single(findings).Column);
    }

    [Fact]
    public void Apply_reports_each_guard()
    {
        Assert.Equal(2, Run("public IEnumerable<int> Take(string s, int n) { ArgumentNullException.ThrowIfNull(s); if (n < 0) throw new ArgumentOutOfRangeException(nameof(n)); yield return n; }").Findings.Count);
    }

    [Theory]
    [InlineData("private IEnumerable<int> Take(int n) { if (n < 0) throw new ArgumentOutOfRangeException(nameof(n)); yield return n; }")]
    [InlineData("internal IEnumerable<int> Take(int n) { if (n < 0) throw new ArgumentOutOfRangeException(nameof(n)); yield return n; }")]
    [InlineData("public IEnumerable<int> Take(int n) { yield return 0; if (n < 0) throw new ArgumentOutOfRangeException(nameof(n)); }")]
    [InlineData("public IEnumerable<int> Take(int[] xs) { foreach (var x in xs) { if (x < 0) throw new ArgumentException(\"x\"); yield return x; } }")]
    [InlineData("public IEnumerable<int> Take(int n) { if (n < 0) throw new InvalidOperationException(); yield return n; }")]
    [InlineData("public int Count(int n) { if (n < 0) throw new ArgumentOutOfRangeException(nameof(n)); return n; }")]
    [InlineData("public IEnumerable<int> Take(int n) { if (n < 0) throw new ArgumentOutOfRangeException(nameof(n)); return Iterate(); IEnumerable<int> Iterate() { yield return n; } }")]
    public void Apply_skips_non_public_late_looped_other_and_non_iterator_checks(string member)
    {
        Assert.Empty(Run(member).Findings);
    }

    private static (string Source, IReadOnlyList<Finding> Findings) Run(string member)
    {
        var source = $$"""
            using System;
            using System.Collections.Generic;
            using System.Threading.Tasks;

            public class Numbers
            {
                private string? _name;

                {{member}}
            }
            """;
        var ctx = MatchFixtures.Context(source);
        ValidateBeforeYieldPattern.Apply(ctx, MatchFixtures.Id);
        return (source, ctx.Findings);
    }
}
