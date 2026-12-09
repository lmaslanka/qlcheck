using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class UseLambdaParameterPatternTests
{
    [Theory]
    [InlineData("cache.GetOrAdd(key, k => Load(key));", "k => Load(key)", "k => Load(k)")]
    [InlineData("cache.GetOrAdd(_field, f => Load(_field) + _field.Length);", "f => Load(_field)", "f => Load(f) + f.Length")]
    [InlineData("counts.AddOrUpdate(key, k => key.Length, (k, v) => v);", "k => key.Length", "k => k.Length")]
    [InlineData("mine.GetOrAdd(key, k => Load(key));", "k => Load(key)", "k => Load(k)")]
    public void Apply_reports_a_factory_that_reads_the_outer_key(string statement, string reported, string replacement)
    {
        var (source, findings) = Run(statement);

        var finding = Assert.Single(findings);
        Assert.Equal(MatchFixtures.ColumnOfLast(source, reported), finding.Column);
        Assert.Equal(replacement, finding.Replacement);
    }

    [Fact]
    public void Apply_reports_each_lambda()
    {
        Assert.Equal(2, Run("counts.AddOrUpdate(key, k => key.Length, (k, v) => v + key.Length);").Findings.Count);
    }

    [Theory]
    [InlineData("cache.GetOrAdd(key, k => Load(k));")]
    [InlineData("cache.GetOrAdd(key, _ => Load(key));")]
    [InlineData("cache.GetOrAdd(user.Name, k => Load(user.Name));")]
    [InlineData("plain.TryAdd(key, Load(key));")]
    [InlineData("cache.GetOrAdd(key, k => Load(other));")]
    [InlineData("cache.GetOrAdd(key, Load(key));")]
    public void Apply_skips_own_parameters_discards_expressions_other_types_and_other_reads(string statement)
    {
        Assert.Empty(Run(statement).Findings);
    }

    private static (string Source, IReadOnlyList<Finding> Findings) Run(string statement)
    {
        var source = $$"""
            using System.Collections.Concurrent;
            using System.Collections.Generic;

            class User { public string Name { get; set; } = ""; }

            class Mine : ConcurrentDictionary<string, string> { }

            class Cache
            {
                private readonly string _field = "";

                void Use(ConcurrentDictionary<string, string> cache, ConcurrentDictionary<string, int> counts, Mine mine, Dictionary<string, string> plain, string key, string other, User user)
                {
                    {{statement}}
                }

                static string Load(string key) => key;
            }
            """;
        var ctx = MatchFixtures.Context(source);
        UseLambdaParameterPattern.Apply(ctx, MatchFixtures.Id);
        return (source, ctx.Findings);
    }
}
