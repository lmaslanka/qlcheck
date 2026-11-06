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

    [Theory]
    [InlineData("var r = date.ToString(\"yyyy-MM-dd\");")]
    [InlineData("var r = DateTimeOffset.Now.ToString(\"dd/MM HH:mm\");")]
    [InlineData("var r = DateOnly.MinValue.ToString(\"MMMM yyyy\");")]
    public void HardcodedDateFormat_reports_a_custom_date_format(string statement)
    {
        Assert.Single(Run(FormatProviderPatterns.HardcodedDateFormat, statement));
    }

    [Theory]
    [InlineData("var r = date.ToString(\"d\");")]
    [InlineData("var r = date.ToString(\"yyyy-MM-dd\", CultureInfo.InvariantCulture);")]
    [InlineData("var r = date.ToString();")]
    [InlineData("var r = 12.ToString(\"00\");")]
    public void HardcodedDateFormat_skips_standard_formats_providers_and_other_types(string statement)
    {
        Assert.Empty(Run(FormatProviderPatterns.HardcodedDateFormat, statement));
    }

    [Theory]
    [InlineData("var r = 12.ToString();")]
    [InlineData("var r = 1.5.ToString(\"N2\");")]
    [InlineData("var r = int.Parse(text);")]
    [InlineData("var r = decimal.TryParse(text, out var value);")]
    [InlineData("var r = string.Format(\"{0}\", 1);")]
    [InlineData("var r = new StringBuilder().AppendFormat(\"{0}\", 1);")]
    [InlineData("var r = Convert.ToInt32(text);")]
    [InlineData("var r = date.ToString();")]
    [InlineData("var r = new StringBuilder().AppendLine($\"{text}: {date}\");")]
    public void PreferProvider_reports_a_call_with_a_provider_overload(string statement)
    {
        Assert.Single(Run(FormatProviderPatterns.PreferProvider, statement));
    }

    [Theory]
    [InlineData("var r = 12.ToString(CultureInfo.InvariantCulture);")]
    [InlineData("var r = string.Format(CultureInfo.InvariantCulture, \"{0}\", 1);")]
    [InlineData("var r = text.ToString();")]
    [InlineData("var r = true.ToString();")]
    [InlineData("var r = Guid.Empty.ToString();")]
    [InlineData("var r = 'a'.ToString();")]
    [InlineData("var r = DateTime.Parse(text);")]
    [InlineData("var r = text.Trim();")]
    [InlineData("Console.WriteLine(text);")]
    [InlineData("var r = date.ToString(\"yyyy-MM-dd\");")]
    [InlineData("var r = DayOfWeek.Monday.ToString();")]
    [InlineData("var r = new StringBuilder().AppendLine($\"{text}: {DayOfWeek.Monday}\");")]
    public void PreferProvider_skips_calls_with_a_provider_or_none_to_take(string statement)
    {
        Assert.Empty(Run(FormatProviderPatterns.PreferProvider, statement));
    }

    private static IReadOnlyList<Finding> Run(Action<WalkContext, string> apply, string statement)
    {
        var ctx = MatchFixtures.Context($$"""
            using System;
            using System.Globalization;
            using System.Text;

            class C
            {
                void M(string text, DateTime date)
                {
                    {{statement}}
                }
            }
            """);
        apply(ctx, MatchFixtures.Id);
        return ctx.Findings;
    }
}
