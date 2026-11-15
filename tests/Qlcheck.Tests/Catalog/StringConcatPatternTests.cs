using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public class StringConcatPatternTests
{
    private const string NestedReplacement = "$\"x{a}{b}\"";

    private static IReadOnlyList<Finding> Run(string source)
    {
        var ctx = MatchFixtures.Context(source);
        StringConcatPattern.Apply(ctx, MatchFixtures.Id);
        return ctx.Findings;
    }

    [Fact]
    public void Reports_plus_with_string_literal()
    {
        const string source = """
            class C
            {
                string M(string name) => "Hello " + name;
            }
            """;

        var finding = Assert.Single(Run(source));
        Assert.Equal(MatchFixtures.Id, finding.Check);
        Assert.Equal("$\"Hello {name}\"", finding.Replacement);
    }

    [Fact]
    public void Reports_one_finding_for_a_plus_chain()
    {
        const string source = """
            class C
            {
                string M(string a, string b) => "x" + a + b;
            }
            """;

        var finding = Assert.Single(Run(source));
        Assert.Equal(NestedReplacement, finding.Replacement);
    }

    [Fact]
    public void Ignores_numeric_addition()
    {
        const string source = """
            class C
            {
                int M() => 1 + 2;
            }
            """;

        Assert.Empty(Run(source));
    }

    [Fact]
    public void Ignores_unknown_identifier_addition()
    {
        const string source = """
            class C
            {
                int M(int a, int b) => a + b;
            }
            """;

        Assert.Empty(Run(source));
    }

    [Fact]
    public void Reports_string_concat_call()
    {
        const string source = """
            class C
            {
                string M(string name) => string.Concat("Hello ", name);
            }
            """;

        Assert.Single(Run(source));
    }

    [Fact]
    public void Skips_sql_concatenation()
    {
        const string source = """
            class C
            {
                string M() => "NULLIF(" + column.SqlExpression + ", '') " + sqlDirection + " NULLS LAST";
            }
            """;

        Assert.Empty(Run(source));
    }

    [Fact]
    public void Skips_const_concatenation()
    {
        const string source = """
            class C
            {
                const string Name = "a" + "b";
            }
            """;

        Assert.Empty(Run(source));
    }

    [Fact]
    public void Skips_sql_concatenation_via_concat_call()
    {
        const string source = """
            class C
            {
                string M(string dir) => string.Concat("SELECT * FROM t WHERE x = ", dir);
            }
            """;

        Assert.Empty(Run(source));
    }

    [Fact]
    public void Skips_sql_concatenation_starting_with_an_interpolated_segment()
    {
        const string source = """
            class C
            {
                string M(string col, string suffix) => $"SELECT {col} " + suffix;
            }
            """;

        Assert.Empty(Run(source));
    }

    [Fact]
    public void Reports_parenthesized_concatenation()
    {
        const string source = """
            class C
            {
                string M(string a) => ("x" + a);
            }
            """;

        Assert.Single(Run(source));
    }

    [Fact]
    public void Reports_concatenation_with_a_parenthesized_operand()
    {
        const string source = """
            class C
            {
                string M(string name) => ("Hello ") + name;
            }
            """;

        Assert.Single(Run(source));
    }

    [Fact]
    public void Ignores_unqualified_concat_call()
    {
        const string source = """
            class C
            {
                string M(string a, string b) => Concat(a, b);
            }
            """;

        Assert.Empty(Run(source));
    }

    [Fact]
    public void Ignores_invocation_whose_callee_is_not_a_name()
    {
        const string source = """
            class C
            {
                string M(string a, string b) => funcs[0](a, b);
            }
            """;

        Assert.Empty(Run(source));
    }

    [Fact]
    public void Reports_string_dot_net_type_concat_call()
    {
        const string source = """
            class C
            {
                string M(string name) => String.Concat("Hello ", name);
            }
            """;

        Assert.Single(Run(source));
    }

    [Fact]
    public void Reports_fully_qualified_string_concat_call()
    {
        const string source = """
            class C
            {
                string M(string name) => System.String.Concat("Hello ", name);
            }
            """;

        Assert.Single(Run(source));
    }

    [Fact]
    public void Skips_concatenation_inside_an_attribute()
    {
        const string source = """
            class C
            {
                [System.Obsolete("a" + "b")]
                void M() { }
            }
            """;

        Assert.Empty(Run(source));
    }

    [Fact]
    public void Skips_local_const_concatenation()
    {
        const string source = """
            class C
            {
                void M()
                {
                    const string x = "a" + "b";
                }
            }
            """;

        Assert.Empty(Run(source));
    }

    [Fact]
    public void Reports_concatenation_with_an_interpolated_segment_without_a_replacement()
    {
        const string source = """
            class C
            {
                string M(string a, string b) => $"x{a}" + b;
            }
            """;

        var finding = Assert.Single(Run(source));
        Assert.Null(finding.Replacement);
    }

    [Fact]
    public void Escapes_special_characters_in_the_suggested_replacement()
    {
        const string source = """
            class C
            {
                string M(string name) => "line1\n\ttab\\quote\"end\r" + name;
            }
            """;

        var finding = Assert.Single(Run(source));
        Assert.Contains("\\n", finding.Replacement);
        Assert.Contains("\\t", finding.Replacement);
        Assert.Contains("\\\\", finding.Replacement);
        Assert.Contains("\\\"", finding.Replacement);
        Assert.Contains("\\r", finding.Replacement);
    }

    [Fact]
    public void Ignores_concatenation_whose_literal_contains_braces()
    {
        const string source = """
            class C
            {
                const string Fixture = "interface I { }";

                string M() => Fixture + "\nclass C { void M() { } }";
            }
            """;

        Assert.Empty(Run(source));
    }

    [Fact]
    public void Ignores_concat_call_whose_literal_contains_braces()
    {
        const string source = """
            class C
            {
                string M(string x) => string.Concat(x, "{ }");
            }
            """;

        Assert.Empty(Run(source));
    }

    [Theory]
    [InlineData("string M() => \"a\" + \"b\";")]
    [InlineData("string M(int x) => \"a\" + $\"b{x}\";")]
    [InlineData("string M() => string.Concat(\"a\", \"b\");")]
    public void Ignores_concatenation_with_nothing_to_interpolate(string member)
    {
        Assert.Empty(Run($"class C {{ {member} }}"));
    }

    [Fact]
    public void Reports_literals_around_a_value()
    {
        const string source = """
            class C
            {
                string M(string name) => "a" + name + "b";
            }
            """;

        var finding = Assert.Single(Run(source));
        Assert.Equal("$\"a{name}b\"", finding.Replacement);
    }
}
