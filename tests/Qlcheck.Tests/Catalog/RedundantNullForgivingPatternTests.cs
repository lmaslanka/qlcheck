using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class RedundantNullForgivingPatternTests
{
    private const string Prefix = "        ";

    [Theory]
    [InlineData("string s = \"x\"; var n = s!.Length;", "s!", "s")]
    [InlineData("var o = new Foo()!;", "new Foo()!", "new Foo()")]
    [InlineData("var t = \"x\"!;", "\"x\"!", "\"x\"")]
    [InlineData("var me = this!;", "this!", "this")]
    [InlineData("if (maybe != null) { var n = maybe!.Length; }", "maybe!", "maybe")]
    [InlineData("var names = new List<string>(); var copy = names!;", "names!", "names")]
    public void Apply_reports_a_null_forgiving_operator_on_a_value_known_not_null(string statement, string at, string replacement)
    {
        var finding = Assert.Single(Run(statement));
        Assert.Equal(replacement, finding.Replacement);
        Assert.Equal(Prefix.Length + statement.IndexOf(at, StringComparison.Ordinal) + 1, finding.Column);
    }

    [Theory]
    [InlineData("var n = maybe!.Length;")]
    [InlineData("string s = null!;")]
    [InlineData("string s = default!;")]
    [InlineData("var n = Find()!.Length;")]
    [InlineData("List<string?> loose = new(); List<string> strict = loose!;")]
    [InlineData("var f = (Func<string?>)(() => null); Func<string> g = f!;")]
    [InlineData("Take(maybe!); var n = maybe!.Length;")]
    public void Apply_ignores_a_null_forgiving_operator_that_does_something(string statement)
    {
        Assert.Empty(Run(statement));
    }

    [Fact]
    public void Apply_reports_a_second_null_forgiving_operator_after_a_dereference()
    {
        var finding = Assert.Single(Run("var a = maybe!.Length; var b = maybe!.Length;"));
        Assert.Equal(Prefix.Length + "var a = maybe!.Length; var b = ".Length + 1, finding.Column);
    }

    [Fact]
    public void Apply_ignores_a_nullable_disabled_region()
    {
        Assert.Empty(Run("""
            #nullable disable
                    string s = "x"; var n = s!.Length;
            #nullable restore
            """));
    }

    [Fact]
    public void Apply_ignores_a_file_with_errors()
    {
        Assert.Empty(Run("string s = \"x\"; var n = s!.Length; Missing();"));
    }

    private static IReadOnlyList<Finding> Run(string statement)
    {
        var ctx = MatchFixtures.Context($$"""
            #nullable enable
            using System;
            using System.Collections.Generic;

            class Foo
            {
            }

            class C
            {
                void M(string? maybe)
                {
            {{Prefix}}{{statement}}
                }

                static string? Find() => null;

                static void Take(string value)
                {
                }
            }
            """);
        RedundantNullForgivingPattern.Apply(ctx, MatchFixtures.Id);
        return ctx.Findings;
    }
}
