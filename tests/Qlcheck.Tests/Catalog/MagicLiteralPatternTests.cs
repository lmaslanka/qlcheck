using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public class MagicLiteralPatternTests
{
    private const string FortyTwo = "42";

    private const string Pending = "pending";

    private const int Twice = 2;

    private const int Thrice = 3;

    private static IReadOnlyList<Finding> Run(string source)
    {
        var ctx = MatchFixtures.Context(source);
        MagicLiteralPattern.Apply(ctx, MatchFixtures.Id);
        return ctx.Findings;
    }

    [Fact]
    public void Reports_number_repeated_in_file()
    {
        const string source = """
            class C
            {
                int M() => 42;
                int N() => 42;
            }
            """;

        var findings = Run(source);
        Assert.Equal(Twice, findings.Count);
        Assert.All(findings, finding => Assert.Equal(MatchFixtures.Id, finding.Check));
        Assert.All(findings, finding => Assert.Equal(MagicLiteralPattern.NumberMessage(FortyTwo, Twice, MagicLiteralPattern.Scope.File), finding.Message));
        Assert.All(findings, finding => Assert.Null(finding.Replacement));
    }

    [Fact]
    public void Ignores_number_used_once()
    {
        const string source = """
            class C
            {
                int M()
                {
                    return 42;
                }
            }
            """;

        Assert.Empty(Run(source));
    }

    [Fact]
    public void Ignores_string_used_once()
    {
        const string source = """
            class C
            {
                string M() => "pending";
            }
            """;

        Assert.Empty(Run(source));
    }

    [Fact]
    public void Reports_string_repeated_in_file_with_count()
    {
        const string source = """
            class C
            {
                string M() => "pending";
                string N() => "pending";
                bool O(string s) => s == "pending";
            }
            """;

        var findings = Run(source);
        Assert.Equal(Thrice, findings.Count);
        Assert.All(findings, finding => Assert.Equal(MagicLiteralPattern.StringMessage(Pending, Thrice, MagicLiteralPattern.Scope.File), finding.Message));
    }

    [Fact]
    public void Does_not_group_values_of_different_types()
    {
        const string source = """
            class C
            {
                int M() => 5;
                double N() => 5.0;
            }
            """;

        Assert.Empty(Run(source));
    }

    [Fact]
    public void Allows_zero_and_one()
    {
        const string source = """
            class C
            {
                int M() => 0 + 1;
                int N() => 0 + 1;
            }
            """;

        Assert.Empty(Run(source));
    }

    [Fact]
    public void Skips_const_and_enum_members()
    {
        const string source = """
            class C
            {
                const int Max = 42;
                const int Min = -42;
                enum Kind { A = 42 }
            }
            """;

        Assert.Empty(Run(source));
    }

    [Fact]
    public void Skips_const_string_and_empty_string()
    {
        const string source = """
            class C
            {
                const string Name = "pending";
                const string Other = "pending";
                string M() => "";
                string N() => "";
            }
            """;

        Assert.Empty(Run(source));
    }

    [Fact]
    public void Skips_multi_word_messages()
    {
        const string source = """
            class C
            {
                string M() => "User not found";
                string N() => "User not found";
            }
            """;

        Assert.Empty(Run(source));
    }

    [Fact]
    public void Skips_long_strings()
    {
        const string source = """
            class C
            {
                string M() => "abcdefghijklmnopqrstuvwxyzabcdefghijklmnopq";
                string N() => "abcdefghijklmnopqrstuvwxyzabcdefghijklmnopq";
            }
            """;

        Assert.Empty(Run(source));
    }

    [Fact]
    public void Skips_sql_fragments()
    {
        const string source = """
            class C
            {
                string M() => "NULLIF(";
                string N() => "NULLIF(";
            }
            """;

        Assert.Empty(Run(source));
    }

    [Fact]
    public void Skips_dotted_names()
    {
        const string source = """
            class C
            {
                string M() => "letter.world";
                string N() => "letter.world";
            }
            """;

        Assert.Empty(Run(source));
    }

    [Fact]
    public void Skips_exception_messages()
    {
        const string source = """
            class C
            {
                void M() => throw new InvalidOperationException("gone");
                void N() => throw new InvalidOperationException("gone");
            }
            """;

        Assert.Empty(Run(source));
    }

    [Fact]
    public void Skips_attribute_arguments()
    {
        const string source = """
            [System.Obsolete("gone")]
            class C { }
            [System.Obsolete("gone")]
            class D { }
            """;

        Assert.Empty(Run(source));
    }

    [Fact]
    public void Skips_strings_in_array_initializer()
    {
        const string source = """
            class C
            {
                string[] M() => new string[] { "Chiapas", "Chiapas" };
            }
            """;

        Assert.Empty(Run(source));
    }

    [Fact]
    public void Skips_strings_in_collection_initializer()
    {
        const string source = """
            class C
            {
                System.Collections.Generic.List<string> M() => new System.Collections.Generic.List<string> { "Chiapas", "Chiapas" };
            }
            """;

        Assert.Empty(Run(source));
    }

    [Fact]
    public void Skips_strings_in_collection_expression()
    {
        const string source = """
            class C
            {
                string[] M() => ["Chiapas", "Chiapas"];
            }
            """;

        Assert.Empty(Run(source));
    }

    [Fact]
    public void Reports_string_in_object_initializer()
    {
        const string source = """
            class Foo { public string Name; }
            class C
            {
                Foo M() => new Foo { Name = "pending" };
                Foo N() => new Foo { Name = "pending" };
            }
            """;

        var findings = Run(source);
        Assert.Equal(Twice, findings.Count);
        Assert.All(findings, finding => Assert.Equal(MagicLiteralPattern.StringMessage(Pending, Twice, MagicLiteralPattern.Scope.File), finding.Message));
    }

    [Fact]
    public void Reports_number_in_array_initializer()
    {
        const string source = """
            class C
            {
                int[] M() => new int[] { 42, 42 };
            }
            """;

        Assert.Equal(Twice, Run(source).Count);
    }

    [Fact]
    public void Ignores_boolean_literal()
    {
        const string source = """
            class C
            {
                bool M() => true;
                bool N() => true;
            }
            """;

        Assert.Empty(Run(source));
    }

    [Fact]
    public void Skips_string_thrown_from_a_generic_exception_type()
    {
        const string source = """
            class MyException<T> : System.Exception { }
            class C
            {
                void M() => throw new MyException<int>("magicvalue");
                void N() => throw new MyException<int>("magicvalue");
            }
            """;

        Assert.Empty(Run(source));
    }

    [Fact]
    public void Reports_number_arguments_and_parameter_defaults()
    {
        const string source = """
            class C
            {
                void M(int x = 42)
                {
                    Foo(42);
                    for (var i = 42; i < Bound; i++) { }
                }
            }
            """;

        var findings = Run(source);
        Assert.Equal(Thrice, findings.Count);
        Assert.All(findings, finding => Assert.Equal(MagicLiteralPattern.NumberMessage(FortyTwo, Thrice, MagicLiteralPattern.Scope.File), finding.Message));
    }

    [Fact]
    public void Skips_local_const_number()
    {
        const string source = """
            class C
            {
                void M()
                {
                    const int x = 42;
                    const int y = 42;
                }
            }
            """;

        Assert.Empty(Run(source));
    }

    [Fact]
    public void Reports_magic_decimal_number()
    {
        const string source = """
            class C
            {
                decimal M() => 2.5m;
                decimal N() => 2.5m;
            }
            """;

        var findings = Run(source);
        Assert.Equal(Twice, findings.Count);
        Assert.Equal(MagicLiteralPattern.NumberMessage("2.5m", Twice, MagicLiteralPattern.Scope.File), findings[0].Message);
    }

    [Fact]
    public void Ignores_a_repeated_password_so_the_message_never_prints_it()
    {
        const string source = """
            class C
            {
                string Password { get; set; }
                void M() => Password = "Hunter2!";
                void N(Client c) => c.Login(password: "Hunter2!");
            }

            class Client { public void Login(string password) { } }
            """;

        Assert.Empty(Run(source));
    }

    [Fact]
    public void Ignores_a_repeated_known_token()
    {
        var token = FakeSecrets.GitHub;
        var source = $$"""
            class C
            {
                string M() => "{{token}}";
                string N() => "{{token}}";
            }
            """;

        Assert.Empty(Run(source));
    }

    [Fact]
    public void Ignores_a_literal_used_once_in_each_of_two_tests()
    {
        const string source = """
            class T
            {
                [Fact] void A() => Use("pending");
                [Fact] void B() => Use("pending");
                void Use(string value) { }
            }
            """;

        Assert.Empty(Run(source));
    }

    [Fact]
    public void A_test_literal_does_not_count_with_the_same_literal_outside_tests()
    {
        const string source = """
            class T
            {
                [Fact] void A() => Use(42);
                int Helper() => 42;
                void Use(int value) { }
            }
            """;

        Assert.Empty(Run(source));
    }

    [Theory]
    [InlineData("Fact")]
    [InlineData("Theory")]
    [InlineData("TestMethod")]
    [InlineData("FactAttribute")]
    public void Reports_a_literal_repeated_in_one_test_as_in_this_test(string attribute)
    {
        var source = $$"""
            class T
            {
                [{{attribute}}] void A() { Use("pending"); Use("pending"); }
                void Use(string value) { }
            }
            """;

        var findings = Run(source);
        Assert.Equal(Twice, findings.Count);
        Assert.All(findings, finding => Assert.Equal(
            MagicLiteralPattern.StringMessage(Pending, Twice, MagicLiteralPattern.Scope.Test), finding.Message));
    }

    [Fact]
    public void Ignores_the_expected_value_of_an_assertion()
    {
        const string source = """
            class T
            {
                [Fact] void A(string a, string b) { Assert.Equal("pending", a); Assert.Equal("pending", b); }
            }
            """;

        Assert.Empty(Run(source));
    }

    [Fact]
    public void Reports_a_literal_repeated_as_the_actual_value_of_assertions()
    {
        const string source = """
            class T
            {
                [Fact] void A(string y) { Assert.Equal(y, "pending"); Assert.Equal(y, "pending"); }
            }
            """;

        Assert.Equal(Twice, Run(source).Count);
    }
}
