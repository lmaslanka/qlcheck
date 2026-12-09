using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class PreferLinqPatternTests
{
    [Theory]
    [InlineData("foreach (var x in xs) { list.Add(x); }", "Use `list.AddRange(xs)`.")]
    [InlineData("foreach (var x in xs) { set.Add(x); }", "Use `set.UnionWith(xs)`.")]
    [InlineData("foreach (var x in xs) { list.Add(x * 2); }", "Use `list.AddRange(xs.Select(x => x * 2))`.")]
    [InlineData("foreach (var x in xs) { list.Add(x\n * 2); }", "Use `list.AddRange(xs.Select(...))`.")]
    [InlineData("foreach (var x in xs) { list.Add(x + x + x + x + x + x + x + x + x + x + x + x); }", "Use `list.AddRange(xs.Select(...))`.")]
    public void A_target_with_a_bulk_add_is_told_to_use_it(string loop, string detail)
    {
        var finding = Assert.Single(Findings(loop));

        Assert.EndsWith(detail, finding.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("var fresh = new System.Collections.Generic.List<int>(); foreach (var x in xs) { fresh.Add(x); }")]
    [InlineData("System.Collections.Generic.ICollection<int> fresh = new System.Collections.Generic.List<int>(); foreach (var x in xs) { fresh.Add(x); }")]
    [InlineData("var fresh = new System.Collections.ObjectModel.Collection<int>(); foreach (var x in xs) { fresh.Add(x); }")]
    [InlineData("System.Collections.ObjectModel.Collection<int> fresh = []; foreach (var x in xs) { fresh.Add(x); }")]
    public void A_fresh_empty_local_is_built_from_the_source(string loop)
    {
        var finding = Assert.Single(Findings(loop));

        Assert.EndsWith(
            "Build `fresh` from `xs` (`ToList()`, `ToHashSet()` or `[.. xs]`) instead of adding in a loop.",
            finding.Message,
            StringComparison.Ordinal);
    }

    // Collection expressions need C# 12 (plan 36).
    [Theory]
    [InlineData("11", "Build `fresh` from `xs` (`ToList()` or `ToHashSet()`) instead of adding in a loop.")]
    [InlineData("12", "Build `fresh` from `xs` (`ToList()`, `ToHashSet()` or `[.. xs]`) instead of adding in a loop.")]
    public void A_fresh_empty_local_is_built_with_what_the_project_language_version_compiles(string langVersion, string detail)
    {
        var finding = Assert.Single(Findings("var fresh = new System.Collections.Generic.List<int>(); foreach (var x in xs) { fresh.Add(x); }", langVersion));

        Assert.Equal($"{MatchFixtures.Message} {detail}", finding.Message);
    }

    [Theory]
    [InlineData("foreach (var x in xs) { args.Add(x.ToString()); }")]
    [InlineData("foreach (var x in xs) list.Add(x);")]
    [InlineData("var fresh = new System.Collections.Generic.Queue<int>(); foreach (var x in xs) { fresh.Enqueue(x); }")]
    [InlineData("foreach (var x in xs) { if (x > 0) { set.Add(x); } else { set.Remove(x); } }")]
    [InlineData("foreach (var x in xs) { var added = set.Add(x); }")]
    [InlineData("foreach (var x in xs) { Log(\".Add(\"); }")]
    [InlineData("var fresh = new System.Collections.ObjectModel.Collection<int> { 1 }; foreach (var x in xs) { fresh.Add(x); }")]
    [InlineData("var fresh = new System.Collections.ObjectModel.Collection<int>(); Log(\"\"); foreach (var x in xs) { fresh.Add(x); }")]
    public void Other_loops_are_not_reported(string loop)
    {
        Assert.Empty(Findings(loop));
    }

    [Fact]
    public void A_loop_that_awaits_before_adding_is_not_reported()
    {
        var ctx = MatchFixtures.Context(
            """
            class Holder
            {
                async System.Threading.Tasks.Task M(int[] source, System.Collections.Generic.List<int> items)
                {
                    foreach (var item in source)
                    {
                        items.Add(await Check(item));
                    }
                }

                System.Threading.Tasks.Task<int> Check(int item) => System.Threading.Tasks.Task.FromResult(item);
            }
            """);
        PreferLinqPattern.Apply(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    // `ToHashSet` is .NET Core 2.0, .NET Standard 2.1 and .NET Framework 4.7.2 (plan 40): below it the detail names
    // `new HashSet<T>(...)`.
    [Theory]
    [InlineData("netstandard2.0", "12", "(`ToList()`, `new HashSet<T>(...)` or `[.. xs]`)")]
    [InlineData("net471", null, "(`ToList()` or `new HashSet<T>(...)`)")]
    [InlineData("net472", null, "(`ToList()` or `ToHashSet()`)")]
    [InlineData("netstandard2.1", "12", "(`ToList()`, `ToHashSet()` or `[.. xs]`)")]
    public void A_fresh_empty_local_is_built_with_what_every_target_has(string tfms, string? langVersion, string builds)
    {
        var finding = Assert.Single(Findings("var fresh = new System.Collections.Generic.List<int>(); foreach (var x in xs) { fresh.Add(x); }", langVersion, tfms));

        Assert.Equal($"{MatchFixtures.Message} Build `fresh` from `xs` {builds} instead of adding in a loop.", finding.Message);
    }

    private static List<Finding> Findings(string loop, string? langVersion = null, string tfms = "")
    {
        var ctx = MatchFixtures.Context(
            $$"""
            using System.Linq;

            class C
            {
                void M(
                    int[] xs,
                    System.Collections.Generic.List<int> list,
                    System.Collections.Generic.HashSet<int> set,
                    System.Collections.ObjectModel.Collection<string> args)
                {
                    {{loop}}
                }

                void Log(string s) { }
            }
            """,
            targetFrameworks: tfms.Split(';', StringSplitOptions.RemoveEmptyEntries),
            properties: MatchFixtures.Properties(langVersion));
        PreferLinqPattern.Apply(ctx, MatchFixtures.Id);
        return ctx.Findings;
    }
}
