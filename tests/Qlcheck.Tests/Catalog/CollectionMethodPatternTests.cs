using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class CollectionMethodPatternTests
{
    [Theory]
    [InlineData("var r = items.Any(x => x == value);", "items.Contains(value)")]
    [InlineData("var r = items.Any(x => value == x);", "items.Contains(value)")]
    [InlineData("var r = list.Any((x) => x == value);", "list.Contains(value)")]
    [InlineData("var r = names.Any(n => n == \"a\");", "names.Contains(\"a\")")]
    [InlineData("var r = days.Any(d => d == DayOfWeek.Monday);", "days.Contains(DayOfWeek.Monday)")]
    [InlineData("var r = items.AsQueryable().Any(x => x == value);", "items.AsQueryable().Contains(value)")]
    public void Contains_reports_any_with_an_equality_on_its_parameter(string statement, string replacement)
    {
        var finding = Assert.Single(Run(CollectionMethodPattern.Contains, statement));

        Assert.EndsWith($"Use `{replacement}`.", finding.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("var r = items.Any(x => x == x);")]
    [InlineData("var r = items.Any(x => x > value);")]
    [InlineData("var r = items.Any(x => x + 1 == value);")]
    [InlineData("var r = items.Any(x => x != value);")]
    [InlineData("var r = pairs.Any(p => p.Key == value);")]
    [InlineData("var r = boxes.Any(b => b == box);")]
    [InlineData("var r = items.Any();")]
    [InlineData("var r = new Bag().Any(x => x == value);")]
    public void Contains_skips_other_shapes(string statement)
    {
        Assert.Empty(Run(CollectionMethodPattern.Contains, statement));
    }

    [Theory]
    [InlineData("var r = list.Any(x => x > value);", "list.Exists(x => x > value)")]
    [InlineData("var r = items.Any(x => x > value);", "Array.Exists(items, x => x > value)")]
    [InlineData("var r = list.Any(IsBig);", "list.Exists(IsBig)")]
    public void Exists_reports_any_with_a_predicate_on_a_list_or_array(string statement, string replacement)
    {
        var finding = Assert.Single(Run(CollectionMethodPattern.Exists, statement));

        Assert.EndsWith($"Use `{replacement}`.", finding.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("var r = list.Any();")]
    [InlineData("var r = list.Any(x => x == value);")]
    [InlineData("var r = names.Any(n => n.Length > 1);")]
    [InlineData("var r = list.AsQueryable().Any(x => x > value);")]
    [InlineData("var r = list.Exists(x => x > value);")]
    public void Exists_skips_other_receivers_and_the_contains_shape(string statement)
    {
        Assert.Empty(Run(CollectionMethodPattern.Exists, statement));
    }

    [Theory]
    [InlineData("var r = list.All(x => x > value);", "list.TrueForAll(x => x > value)")]
    [InlineData("var r = items.All(x => x > value);", "Array.TrueForAll(items, x => x > value)")]
    public void TrueForAll_reports_all_on_a_list_or_array(string statement, string replacement)
    {
        var finding = Assert.Single(Run(CollectionMethodPattern.TrueForAll, statement));

        Assert.EndsWith($"Use `{replacement}`.", finding.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("var r = names.All(n => n.Length > 1);")]
    [InlineData("var r = list.AsQueryable().All(x => x > value);")]
    [InlineData("var r = list.Any(x => x > value);")]
    public void TrueForAll_skips_other_receivers(string statement)
    {
        Assert.Empty(Run(CollectionMethodPattern.TrueForAll, statement));
    }

    private static IReadOnlyList<Finding> Run(Action<WalkContext, string> apply, string statement)
    {
        var ctx = MatchFixtures.Context($$"""
            using System;
            using System.Collections.Generic;
            using System.Linq;

            class Box
            {
            }

            class Bag
            {
                public bool Any(Func<int, bool> predicate) => true;
            }

            class C
            {
                static bool IsBig(int x) => x > 9;

                void M(int[] items, List<int> list, IEnumerable<string> names, DayOfWeek[] days, Dictionary<int, int> pairs, Box[] boxes, Box box, int value)
                {
                    {{statement}}
                }
            }
            """);
        apply(ctx, MatchFixtures.Id);
        return ctx.Findings;
    }
}
