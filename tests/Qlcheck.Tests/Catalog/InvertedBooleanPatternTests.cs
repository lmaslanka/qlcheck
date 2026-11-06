using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class InvertedBooleanPatternTests
{
    [Theory]
    [InlineData("!(count == 2)", "count != 2")]
    [InlineData("!(name != null)", "name == null")]
    [InlineData("!(ratio == 0.5)", "ratio != 0.5")]
    [InlineData("!(count < 10)", "count >= 10")]
    [InlineData("!(count >= limit)", "count < limit")]
    [InlineData("!(day > DayOfWeek.Monday)", "day <= DayOfWeek.Monday")]
    public void Inverted_comparison_is_reported_with_its_inverse(string condition, string inverse)
    {
        var finding = Assert.Single(Run(condition));

        Assert.EndsWith($"Use `{inverse}`.", finding.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("!(ratio < 0.5)")]
    [InlineData("!flag")]
    [InlineData("!(flag && count == 2)")]
    [InlineData("!(name is null)")]
    [InlineData("count != 2")]
    public void Other_shapes_are_not_reported(string condition)
    {
        Assert.Empty(Run(condition));
    }

    private static IReadOnlyList<Finding> Run(string condition)
    {
        var ctx = MatchFixtures.Context($$"""
            using System;

            class C
            {
                bool M(int count, int limit, string? name, double ratio, DayOfWeek day, bool flag) => {{condition}};
            }
            """);
        InvertedBooleanPattern.Apply(ctx, MatchFixtures.Id);
        return ctx.Findings;
    }
}
