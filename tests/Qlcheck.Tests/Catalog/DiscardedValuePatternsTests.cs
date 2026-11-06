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

    private static IReadOnlyList<Finding> Run(Action<WalkContext, string> apply, string statement)
    {
        var ctx = MatchFixtures.Context($$"""
            class Box
            {
            }

            class C
            {
                void M()
                {
                    {{statement}}
                }

                void Use(Box box)
                {
                }
            }
            """);
        apply(ctx, MatchFixtures.Id);
        return ctx.Findings;
    }
}
