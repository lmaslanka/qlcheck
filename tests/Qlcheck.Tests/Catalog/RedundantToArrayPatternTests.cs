using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class RedundantToArrayPatternTests
{
    private const string Prefix = "        ";

    [Theory]
    [InlineData("foreach (var c in s.ToCharArray()) Use(c);", "s.ToCharArray()")]
    [InlineData("var c = s.ToCharArray()[0];", "s.ToCharArray()")]
    [InlineData("foreach (var c in span.ToArray()) Use(c);", "span.ToArray()")]
    [InlineData("var c = writable.ToArray()[1];", "writable.ToArray()")]
    [InlineData("var n = q.ToList().Count();", "q.ToList()")]
    [InlineData("var any = q.ToArray().Any();", "q.ToArray()")]
    [InlineData("var f = q.ToList().First();", "q.ToList()")]
    [InlineData("var f = q.ToList().FirstOrDefault(x => x > 1);", "q.ToList()")]
    [InlineData("var f = q.ToArray().Single();", "q.ToArray()")]
    [InlineData("var f = q.ToList().SingleOrDefault();", "q.ToList()")]
    [InlineData("var f = q.ToList().Last();", "q.ToList()")]
    [InlineData("var f = q.ToArray().LastOrDefault();", "q.ToArray()")]
    [InlineData("var has = q.ToList().Contains(1);", "q.ToList()")]
    [InlineData("var has = q.ToArray().Contains(1);", "q.ToArray()")]
    [InlineData("var e = q.ToArray().ElementAt(2);", "q.ToArray()")]
    public void Apply_reports_a_copy_used_once(string statement, string at)
    {
        var finding = Assert.Single(Run(statement));
        Assert.Equal(Prefix.Length + statement.IndexOf(at, StringComparison.Ordinal) + 1, finding.Column);
        Assert.Null(finding.Replacement);
    }

    [Theory]
    [InlineData("foreach (var x in list.ToList()) list.Remove(x);")]
    [InlineData("var copy = q.ToList();")]
    [InlineData("Take(s.ToCharArray());")]
    [InlineData("var chars = s.ToCharArray(); chars[0] = 'x';")]
    [InlineData("var c = s.ToCharArray(0, 2)[0];")]
    [InlineData("var w = q.ToList().Where(x => x > 0);")]
    [InlineData("var n = q.ToList().Count;")]
    [InlineData("var b = bag.ToArray()[0];")]
    [InlineData("var c = ToCharArray()[0];")]
    public void Apply_ignores_a_copy_that_is_kept_or_needed(string statement)
    {
        Assert.Empty(Run(statement));
    }

    private static IReadOnlyList<Finding> Run(string statement)
    {
        var ctx = MatchFixtures.Context($$"""
            using System;
            using System.Collections.Generic;
            using System.Linq;

            class Bag
            {
                public int[] ToArray() => [];
            }

            class C
            {
                void M(string s, ReadOnlySpan<char> span, Span<int> writable, IEnumerable<int> q, List<int> list, Bag bag)
                {
            {{Prefix}}{{statement}}
                }

                static char[] ToCharArray() => [];

                static void Use(char c)
                {
                }

                static void Take(char[] chars)
                {
                }
            }
            """);
        RedundantToArrayPattern.Apply(ctx, MatchFixtures.Id);
        return ctx.Findings;
    }
}
