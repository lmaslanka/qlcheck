using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class FormatStringPatternTests
{
    [Theory]
    [InlineData("string.Format(\"{0} {1}\", 1);", "`{1}` has no argument; there is 1.")]
    [InlineData("string.Format(\"{0} {3}\", 1, 2, 3);", "`{3}` has no argument; there are 3.")]
    [InlineData("string.Format(\"{0}\", 1, 2);", "Argument 1 is not used; add `{1}` or remove it.")]
    [InlineData("string.Format(\"{0\", 1);", "Its braces do not match")]
    [InlineData("string.Format(\"a } b {0}\", 1);", "Its braces do not match")]
    [InlineData("string.Format(\"{x}\", 1);", "Its braces do not match")]
    [InlineData("string.Format(CultureInfo.InvariantCulture, \"{1}\", 1);", "`{1}` has no argument")]
    [InlineData("new StringBuilder().AppendFormat(\"{0} {1} {2} {3} {4}\", 1, 2, 3, 4);", "`{4}` has no argument")]
    [InlineData("Console.WriteLine(\"{1}\", 1);", "`{1}` has no argument")]
    [InlineData("string.Format(Template, 1);", "`{1}` has no argument")]
    public void Invalid_format_strings_are_reported(string statement, string detail)
    {
        var finding = Assert.Single(Run(statement));

        Assert.Contains(detail, finding.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("string.Format(\"{0} {1}\", 1, 2);")]
    [InlineData("string.Format(\"{{literal}} {0,-5:N2}\", 1.5);")]
    [InlineData("string.Format(\"{1} {0} {1}\", 1, 2);")]
    [InlineData("string.Format(\"{0:yyyy-MM-dd}\", DateTime.Now);")]
    [InlineData("string.Format(text, 1);")]
    [InlineData("string.Format(\"{0} {1}\", values);")]
    [InlineData("Console.WriteLine(\"{0}\");")]
    [InlineData("Format(\"{1}\", 1);")]
    public void Valid_unknown_and_unrelated_formats_are_not_reported(string statement)
    {
        Assert.Empty(Run(statement));
    }

    private static IReadOnlyList<Finding> Run(string statement)
    {
        var ctx = MatchFixtures.Context($$"""
            using System;
            using System.Globalization;
            using System.Text;

            class C
            {
                const string Template = "{0} {1}";

                static string Format(string format, object arg) => format;

                void M(string text, object[] values)
                {
                    {{statement}}
                }
            }
            """);
        FormatStringPattern.Apply(ctx, MatchFixtures.Id);
        return ctx.Findings;
    }
}
