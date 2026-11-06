using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class FormatProviderPatternsTests
{
    [Theory]
    [InlineData("var r = DateTime.Parse(text);")]
    [InlineData("var r = DateTimeOffset.TryParse(text, out var value);")]
    [InlineData("var r = TimeSpan.Parse(text);")]
    [InlineData("var r = DateOnly.Parse(text);")]
    public void ParseProvider_reports_date_parsing_without_a_provider(string statement)
    {
        Assert.Single(Run(FormatProviderPatterns.ParseProvider, statement));
    }

    [Theory]
    [InlineData("var r = DateTime.Parse(text, CultureInfo.InvariantCulture);")]
    [InlineData("var r = DateTime.ParseExact(text, \"yyyy\", CultureInfo.InvariantCulture);")]
    [InlineData("var r = DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var value);")]
    [InlineData("var r = int.Parse(text);")]
    public void ParseProvider_skips_calls_with_a_provider_and_other_types(string statement)
    {
        Assert.Empty(Run(FormatProviderPatterns.ParseProvider, statement));
    }

    private static IReadOnlyList<Finding> Run(Action<WalkContext, string> apply, string statement)
    {
        var ctx = MatchFixtures.Context($$"""
            using System;
            using System.Globalization;

            class C
            {
                void M(string text)
                {
                    {{statement}}
                }
            }
            """);
        apply(ctx, MatchFixtures.Id);
        return ctx.Findings;
    }
}
