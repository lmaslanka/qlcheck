using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class DoubleDictionaryLookupPatternTests
{
    [Theory]
    [InlineData("if (map.ContainsKey(key)) total += map[key];", "if (map.TryGetValue(key, out var value))")]
    [InlineData("if (map.ContainsKey(key)) { Use(map[key]); Use(map[key]); }", "if (map.TryGetValue(key, out var value))")]
    [InlineData("if (readOnly.ContainsKey(key)) { total = readOnly[key]; }", "if (readOnly.TryGetValue(key, out var value))")]
    [InlineData("if (map.ContainsKey(key) && map[key] > 0) total++;", "map.TryGetValue(key, out var value) && ...")]
    [InlineData("total = map.ContainsKey(key) ? map[key] : 0;", "map.GetValueOrDefault(key, 0)")]
    [InlineData("total = map.ContainsKey(key) ? map[key] + 1 : Next();", "map.TryGetValue(key, out var value) ? ... : ...")]
    [InlineData("if (!map.ContainsKey(key)) { return; } total = map[key];", "if (!map.TryGetValue(key, out var value))")]
    [InlineData("if (!map.ContainsKey(key)) throw new KeyNotFoundException(key); Use(map[key]);", "if (!map.TryGetValue(key, out var value))")]
    [InlineData("if (map.ContainsKey(key)) { Use(map[key]); return; }", "if (map.TryGetValue(key, out var value))")]
    [InlineData("if (this.prices.ContainsKey(key)) total = this.prices[key];", "if (this.prices.TryGetValue(key, out var value))")]
    public void Apply_reports_a_contains_key_guard_before_a_read(string statements, string advice)
    {
        var finding = Assert.Single(Run(statements));
        Assert.Contains(advice, finding.Message);
        Assert.Null(finding.Replacement);
    }

    [Theory]
    [InlineData("if (map.ContainsKey(key)) { map.Remove(key); total = map[key]; }")]
    [InlineData("if (map.ContainsKey(key)) { Mutate(map); total = map[key]; }")]
    [InlineData("if (map.ContainsKey(key)) { key = Next().ToString(); total = map[key]; }")]
    [InlineData("if (map.ContainsKey(key)) map[key] = 1;")]
    [InlineData("if (map.ContainsKey(key)) map[key]++;")]
    [InlineData("if (map.ContainsKey(key)) map[key] += 1;")]
    [InlineData("if (map.ContainsKey(key)) total = map[other];")]
    [InlineData("if (map.ContainsKey(Key())) total = map[Key()];")]
    [InlineData("if (map.ContainsKey(key)) total = 1; else total = map[key];")]
    [InlineData("if (!map.ContainsKey(key)) total = map[key];")]
    [InlineData("if (!map.ContainsKey(key)) { total = 1; } total = map[key];")]
    [InlineData("if (!map.ContainsKey(key)) { return; } map.Clear(); total = map[key];")]
    [InlineData("if (lookup.ContainsKey(key)) total = lookup[key];")]
    [InlineData("total = map.ContainsKey(key) ? 0 : map[key];")]
    public void Apply_ignores_guards_without_a_second_lookup(string statements)
    {
        Assert.Empty(Run(statements));
    }

    private static IReadOnlyList<Finding> Run(string statements)
    {
        var ctx = MatchFixtures.Context($$"""
            using System.Collections.Generic;

            class Lookup
            {
                public bool ContainsKey(string key) => false;

                public int this[string key] => 0;
            }

            class C
            {
                private readonly Dictionary<string, int> prices = [];

                void M(Dictionary<string, int> map, IReadOnlyDictionary<string, int> readOnly, Lookup lookup, string key, string other, int total)
                {
                    {{statements}}
                }

                void Use(int value)
                {
                }

                void Mutate(Dictionary<string, int> map)
                {
                }

                int Next() => 1;

                string Key() => "k";
            }
            """);
        DoubleDictionaryLookupPattern.Apply(ctx, MatchFixtures.Id);
        return ctx.Findings;
    }
}
