using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class RedundantCastPatternTests
{
    private const string Prefix = "        ";

    [Theory]
    [InlineData("var m = (int)n;", "(int)n", "n")]
    [InlineData("var t = (string)s;", "(string)s", "s")]
    [InlineData("var t = s as string;", "s as string", "s")]
    [InlineData("var m = (int)(n + 1);", "(int)(n + 1)", "(n + 1)")]
    [InlineData("var m = (int)Get();", "(int)Get()", "Get()")]
    [InlineData("var c = (Color)color;", "(Color)color", "color")]
    [InlineData("var p = ((int x, int y))pair;", "((int x, int y))pair", "pair")]
    [InlineData("var l = (List<string>)list;", "(List<string>)list", "list")]
    public void Apply_reports_a_cast_to_the_value_s_own_type_with_the_operand_as_replacement(string statement, string at, string replacement)
    {
        var finding = Assert.Single(Run(statement));
        Assert.Equal(replacement, finding.Replacement);
        Assert.Equal(Prefix.Length + statement.IndexOf(at, StringComparison.Ordinal) + 1, finding.Column);
    }

    [Theory]
    [InlineData("var m = (int)-n;")]
    [InlineData("var m = (int)n++;")]
    public void Apply_reports_a_cast_of_an_operand_that_is_not_primary_without_a_replacement(string statement)
    {
        var finding = Assert.Single(Run(statement));
        Assert.Null(finding.Replacement);
    }

    [Theory]
    [InlineData("var m = (long)n;")]
    [InlineData("var t = (string?)s;")]
    [InlineData("var t = (string)maybe;")]
    [InlineData("var p = ((int a, int b))pair;")]
    [InlineData("var f = (Func<int>)(() => 1);")]
    [InlineData("var o = (object)null;")]
    [InlineData("var t = (string)dyn;")]
    [InlineData("var o = (object)s;")]
    [InlineData("var o = s as object;")]
    [InlineData("var x = (double)d;")]
    [InlineData("var x = (float)f2;")]
    [InlineData("var l = (List<string?>)list;")]
    public void Apply_ignores_a_cast_that_converts(string statement)
    {
        Assert.Empty(Run(statement));
    }

    [Fact]
    public void Apply_ignores_a_file_with_errors()
    {
        Assert.Empty(Run("var m = (int)n; Missing();"));
    }

    private static IReadOnlyList<Finding> Run(string statement)
    {
        var ctx = MatchFixtures.Context($$"""
            #nullable enable
            using System;
            using System.Collections.Generic;

            enum Color
            {
                Red,
            }

            class C
            {
                void M(int n, string s, string? maybe, dynamic dyn, double d, float f2, Color color, (int x, int y) pair, List<string> list)
                {
            {{Prefix}}{{statement}}
                }

                static int Get() => 1;
            }
            """);
        RedundantCastPattern.Apply(ctx, MatchFixtures.Id);
        return ctx.Findings;
    }
}
