using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class DiscardedValuePatternsTests
{
    [Fact]
    public void UseCreatedObject_reports_a_creation_statement()
    {
        Assert.Single(Run(DiscardedValuePatterns.UseCreatedObject, "new Box();"));
    }

    [Theory]
    [InlineData("var box = new Box();")]
    [InlineData("_ = new Box();")]
    [InlineData("Use(new Box());")]
    public void UseCreatedObject_skips_used_creations(string statement)
    {
        Assert.Empty(Run(DiscardedValuePatterns.UseCreatedObject, statement));
    }

    [Theory]
    [InlineData("text.Trim();", "Trim")]
    [InlineData("items.Where(x => x > 1);", "Where")]
    [InlineData("Math.Max(1, 2);", "Max")]
    [InlineData("DateTime.Now.AddDays(1);", "AddDays")]
    [InlineData("ImmutableList<int>.Empty.Add(1);", "Add")]
    [InlineData("Twice(1);", "Twice")]
    public void UseReturnValue_reports_an_ignored_pure_result(string statement, string method)
    {
        var finding = Assert.Single(Run(DiscardedValuePatterns.UseReturnValue, statement));

        Assert.EndsWith($"Use the result of `{method}`; the call changes nothing on its own.", finding.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("var trimmed = text.Trim();")]
    [InlineData("list.Add(1);")]
    [InlineData("new HashSet<int>().Add(1);")]
    [InlineData("Use(new Box());")]
    [InlineData("_ = text.Trim();")]
    public void UseReturnValue_skips_used_results_and_methods_with_effects(string statement)
    {
        Assert.Empty(Run(DiscardedValuePatterns.UseReturnValue, statement));
    }

    [Theory]
    [InlineData("private int Count() => 1; void A() { Count(); } void B() { this.Count(); }")]
    [InlineData("private bool Save(int value) { return value > 0; } void A() { Save(1); }")]
    public void UnusedReturn_reports_a_private_result_every_caller_ignores(string members)
    {
        var finding = Assert.Single(RunMembers(DiscardedValuePatterns.UnusedReturn, members));

        Assert.EndsWith("Every caller ignores the result; make it return nothing.", finding.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("private int Count() => 1; void A() { Count(); } int B() => Count();")]
    [InlineData("private int Count() => 1;")]
    [InlineData("public int Count() => 1; void A() { Count(); }")]
    [InlineData("private Task<int> Count() => Task.FromResult(1); void A() { Count(); }")]
    [InlineData("private int Count() => 1; void A() { Count(); Func<int> f = Count; }")]
    [InlineData("private void Count() { } void A() { Count(); }")]
    public void UnusedReturn_skips_used_public_task_delegate_and_void_methods(string members)
    {
        Assert.Empty(RunMembers(DiscardedValuePatterns.UnusedReturn, members));
    }

    private static IReadOnlyList<Finding> RunMembers(Action<WalkContext, string> apply, string members)
    {
        var ctx = MatchFixtures.Context($$"""
            using System;
            using System.Threading.Tasks;

            class C
            {
                {{members}}
            }
            """);
        apply(ctx, MatchFixtures.Id);
        return ctx.Findings;
    }

    private static IReadOnlyList<Finding> Run(Action<WalkContext, string> apply, string statement)
    {
        var ctx = MatchFixtures.Context($$"""
            using System;
            using System.Collections.Generic;
            using System.Collections.Immutable;
            using System.Diagnostics.Contracts;
            using System.Linq;

            class Box
            {
            }

            class C
            {
                void M(string text, int[] items, List<int> list)
                {
                    {{statement}}
                }

                void Use(Box box)
                {
                }

                [Pure]
                static int Twice(int value) => value * 2;
            }
            """);
        apply(ctx, MatchFixtures.Id);
        return ctx.Findings;
    }
}
