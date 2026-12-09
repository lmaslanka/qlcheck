using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class RedundantEmptyGuardPatternTests
{
    [Theory]
    [InlineData("if (list.Count > 0) foreach (var x in list) Use(x);")]
    [InlineData("if (list.Count > 0) { foreach (var x in list) Use(x); }")]
    [InlineData("if (list.Count != 0) foreach (var x in list) Use(x);")]
    [InlineData("if (list.Count >= 1) foreach (var x in list) Use(x);")]
    [InlineData("if (0 < list.Count) foreach (var x in list) Use(x);")]
    [InlineData("if (array.Length > 0) foreach (var x in array) Use(x);")]
    [InlineData("if (sequence.Count() > 0) foreach (var x in sequence) Use(x);")]
    [InlineData("if (sequence.Any()) foreach (var x in sequence) Use(x);")]
    [InlineData("if (this.items.Count > 0) foreach (var x in this.items) Use(x);")]
    [InlineData("if ((pairs.Length > 0)) foreach (var (a, b) in pairs) Use(a);")]
    public void Apply_reports_an_emptiness_test_with_the_loop_as_replacement(string statement)
    {
        var finding = Assert.Single(Run(statement));
        Assert.Equal(statement[(statement.IndexOf("foreach", StringComparison.Ordinal))..].TrimEnd('}', ' '), finding.Replacement);
        Assert.Equal(9, finding.Column);
    }

    [Fact]
    public void Apply_dedents_a_braced_loop_in_the_replacement()
    {
        var finding = Assert.Single(Run("""
            if (list.Count > 0)
                    {
                        foreach (var x in list)
                        {
                            Use(x);
                        }
                    }
            """));
        Assert.Equal(
            """
            foreach (var x in list)
                    {
                        Use(x);
                    }
            """.ReplaceLineEndings("\n"),
            finding.Replacement?.ReplaceLineEndings("\n"));
    }

    [Theory]
    [InlineData("if (list != null && list.Count > 0) foreach (var x in list) Use(x);")]
    [InlineData("if (list is not null && list.Any()) foreach (var x in list) Use(x);")]
    [InlineData("if (list?.Count > 0) foreach (var x in list) Use(x);")]
    [InlineData("if (list?.Any() == true) foreach (var x in list) Use(x);")]
    [InlineData("if (null != array && array.Length != 0) { foreach (var x in array) Use(x); }")]
    public void Apply_reports_an_emptiness_test_with_a_null_check_without_a_replacement(string statement)
    {
        var finding = Assert.Single(Run(statement));
        Assert.Null(finding.Replacement);
        Assert.Contains("is not null", finding.Message);
    }

    // `is not null` needs C# 9 (plan 36): below it the advice keeps the null check as `!= null`.
    [Theory]
    [InlineData("7.3", "Keep only the null check: `if (list != null) foreach ...`.")]
    [InlineData("9", "Keep only the null check: `if (list is not null) foreach ...`.")]
    public void Apply_keeps_a_null_check_the_project_language_version_compiles(string langVersion, string advice)
    {
        var finding = Assert.Single(Run("if (list != null && list.Count > 0) foreach (var x in list) Use(x);", langVersion));
        Assert.Equal($"{MatchFixtures.Message} {advice}", finding.Message);
    }

    [Theory]
    [InlineData("if (list.Count > 0) foreach (var x in list) Use(x); else Use(0);")]
    [InlineData("if (list.Count > 0) { foreach (var x in list) Use(x); Use(0); }")]
    [InlineData("if (list.Count > 0) { Use(0); foreach (var x in list) Use(x); }")]
    [InlineData("if (list.Count > 0) foreach (var x in other) Use(x);")]
    [InlineData("if (Items().Count > 0) foreach (var x in Items()) Use(x);")]
    [InlineData("if (sequence.Any(x => x > 1)) foreach (var x in sequence) Use(x);")]
    [InlineData("if (list.Count > 0) for (var i = 0; i < list.Count; i++) Use(list[i]);")]
    [InlineData("if (list.Count > 1) foreach (var x in list) Use(x);")]
    [InlineData("if (list.Count == 0) foreach (var x in list) Use(x);")]
    [InlineData("if (list.Count > 0 && flag) foreach (var x in list) Use(x);")]
    [InlineData("if (list != null || list.Count > 0) foreach (var x in list) Use(x);")]
    [InlineData("if (other != null && list.Count > 0) foreach (var x in list) Use(x);")]
    [InlineData("if (box.Count() > 0) foreach (var x in box) Use(x);")]
    public void Apply_ignores_guards_that_are_not_redundant(string statement)
    {
        Assert.Empty(Run(statement));
    }

    private static IReadOnlyList<Finding> Run(string statement, string? langVersion = null)
    {
        var ctx = MatchFixtures.Context($$"""
            using System.Collections;
            using System.Collections.Generic;
            using System.Linq;

            class Box : IEnumerable<int>
            {
                public int Count() => 0;

                public IEnumerator<int> GetEnumerator() => Enumerable.Empty<int>().GetEnumerator();

                IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
            }

            class C
            {
                private readonly List<int> items = [];

                void M(List<int> list, List<int> other, int[] array, IEnumerable<int> sequence, (int, int)[] pairs, Box box, bool flag)
                {
                    {{statement}}
                }

                List<int> Items() => items;

                static void Use(int x)
                {
                }
            }
            """,
            properties: MatchFixtures.Properties(langVersion));
        RedundantEmptyGuardPattern.Apply(ctx, MatchFixtures.Id);
        return ctx.Findings;
    }
}
