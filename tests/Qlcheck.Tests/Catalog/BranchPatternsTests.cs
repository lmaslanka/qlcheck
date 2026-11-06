using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class BranchPatternsTests
{
    [Fact]
    public void NestedBlock_reports_a_bare_block_with_statements()
    {
        Assert.Single(Run(BranchPatterns.NestedBlock, "var a = 1; { var b = a; }"));
    }

    [Theory]
    [InlineData("{ }")]
    [InlineData("if (flag) { return; }")]
    [InlineData("switch (value) { case 1: { break; } }")]
    [InlineData("lock (this) { return; }")]
    public void NestedBlock_skips_empty_and_owned_blocks(string statements)
    {
        Assert.Empty(Run(BranchPatterns.NestedBlock, statements));
    }

    private static IReadOnlyList<Finding> Run(Action<WalkContext, string> apply, string statements)
    {
        var ctx = MatchFixtures.Context($$"""
            class C
            {
                void M(bool flag, int value)
                {
                    {{statements}}
                }
            }
            """);
        apply(ctx, MatchFixtures.Id);
        return ctx.Findings;
    }
}
