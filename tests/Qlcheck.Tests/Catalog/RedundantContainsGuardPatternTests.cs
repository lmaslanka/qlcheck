using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class RedundantContainsGuardPatternTests
{
    [Theory]
    [InlineData("if (!set.Contains(x)) set.Add(x);", "set.Add(x);")]
    [InlineData("if (!set.Contains(x)) { set.Add(x); }", "set.Add(x);")]
    [InlineData("if (list.Contains(x)) list.Remove(x);", "list.Remove(x);")]
    [InlineData("if (set.Contains(x)) set.Remove(x);", "set.Remove(x);")]
    [InlineData("if (map.ContainsKey(key)) map.Remove(key);", "map.Remove(key);")]
    [InlineData("if (!map.ContainsKey(key)) map.Add(key, x);", "map.TryAdd(key, x);")]
    [InlineData("if (!map.ContainsKey(key)) map[key] = 1;", "map.TryAdd(key, 1);")]
    [InlineData("if (!concurrent.ContainsKey(key)) concurrent[key] = x;", "concurrent.TryAdd(key, x);")]
    [InlineData("if (!this.seen.Contains(x)) this.seen.Add(x);", "this.seen.Add(x);")]
    public void Apply_reports_a_guard_with_the_call_as_replacement(string statement, string replacement)
    {
        var finding = Assert.Single(Run(statement));
        Assert.Equal(replacement, finding.Replacement);
    }

    [Theory]
    [InlineData("if (!set.Contains(x)) { set.Add(x); count++; }", "if (set.Add(x))")]
    [InlineData("if (list.Contains(x)) { list.Remove(x); count--; }", "if (list.Remove(x))")]
    [InlineData("if (!map.ContainsKey(key)) { map[key] = x; count++; }", "if (map.TryAdd(key, x))")]
    public void Apply_reports_a_guard_followed_by_more_statements_without_a_replacement(string statement, string advice)
    {
        var finding = Assert.Single(Run(statement));
        Assert.Null(finding.Replacement);
        Assert.Contains(advice, finding.Message);
    }

    [Theory]
    [InlineData("if (!list.Contains(x)) list.Add(x);")]
    [InlineData("if (!immutable.Contains(x)) immutable = immutable.Add(x);")]
    [InlineData("if (!set.Contains(x)) set.Add(x); else count++;")]
    [InlineData("if (!set.Contains(x)) { count++; set.Add(x); }")]
    [InlineData("if (!set.Contains(x)) set.Add(count);")]
    [InlineData("if (!other.Contains(x)) set.Add(x);")]
    [InlineData("if (set.Contains(x)) set.Add(x);")]
    [InlineData("if (!map.ContainsKey(key)) map[key] = Compute(key);")]
    [InlineData("if (!map.ContainsKey(Key())) map.Add(Key(), x);")]
    [InlineData("if (!bag.Contains(x)) bag.Add(x);")]
    [InlineData("if (!sequence.Contains(x)) set.Add(x);")]
    public void Apply_ignores_guards_that_are_not_redundant(string statement)
    {
        Assert.Empty(Run(statement));
    }

    // `Dictionary.TryAdd` and the `TryAdd` extension are .NET Core 2.0 and .NET Standard 2.1 (plan 36, D8): elsewhere
    // the guard is needed, so nothing is reported.
    [Theory]
    [InlineData("netstandard2.0", false)]
    [InlineData("net48", false)]
    [InlineData("netstandard2.0;net8.0", false)]
    [InlineData("netcoreapp2.0", true)]
    [InlineData("netstandard2.1", true)]
    [InlineData("", true)]
    public void Apply_offers_TryAdd_only_where_every_target_has_it(string tfms, bool tryAdd)
    {
        var findings = Run("if (!map.ContainsKey(key)) map[key] = 1;", tfms);

        Assert.Equal(tryAdd ? ["map.TryAdd(key, 1);"] : [], findings.Select(finding => finding.Replacement));
    }

    // The general message names no dictionary call (plan 40, D7): each detail names the exact call.
    [Fact]
    public void The_catalog_message_names_no_TryAdd()
    {
        Assert.Equal(
            "Do not test `Contains` before `Add` or `Remove`: they already handle both cases and return whether they changed the collection. Use the call's result instead (`if (set.Add(item))`).",
            MatchFixtures.CatalogMessage("redundant-contains-guard"));
    }

    [Theory]
    [InlineData("net48", "if (map.ContainsKey(key)) map.Remove(key);", "map.Remove(key);")]
    [InlineData("net8.0", "if (map.ContainsKey(key)) map.Remove(key);", "map.Remove(key);")]
    [InlineData("net8.0", "if (!map.ContainsKey(key)) map[key] = 1;", "map.TryAdd(key, 1);")]
    public void The_details_are_unchanged_on_old_and_new_targets(string tfms, string statement, string replacement)
    {
        Assert.Equal(replacement, Assert.Single(Run(statement, tfms)).Replacement);
    }

    [Fact]
    public void Apply_offers_TryAdd_on_a_concurrent_dictionary_in_every_framework()
    {
        Assert.Equal("concurrent.TryAdd(key, x);", Assert.Single(Run("if (!concurrent.ContainsKey(key)) concurrent[key] = x;", "net48")).Replacement);
    }

    private static IReadOnlyList<Finding> Run(string statement, string tfms = "")
    {
        var ctx = MatchFixtures.Context(
            $$"""
            using System.Collections.Concurrent;
            using System.Collections.Generic;
            using System.Collections.Immutable;
            using System.Linq;

            class HashSet
            {
                public bool Contains(int x) => false;

                public bool Add(int x) => true;
            }

            class C
            {
                private readonly HashSet<int> seen = [];

                void M(
                    HashSet<int> set,
                    HashSet<int> other,
                    List<int> list,
                    ImmutableHashSet<int> immutable,
                    Dictionary<string, int> map,
                    ConcurrentDictionary<string, int> concurrent,
                    HashSet bag,
                    IEnumerable<int> sequence,
                    string key,
                    int x,
                    int count)
                {
                    {{statement}}
                }

                int Compute(string key) => key.Length;

                string Key() => "k";
            }
            """,
            targetFrameworks: tfms.Split(';', StringSplitOptions.RemoveEmptyEntries));
        RedundantContainsGuardPattern.Apply(ctx, MatchFixtures.Id);
        return ctx.Findings;
    }
}
