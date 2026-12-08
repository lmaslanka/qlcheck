using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class PreferNameofPatternTests
{
    [Theory]
    [InlineData("void M(string x) => throw new ArgumentNullException(\"x\");")]
    [InlineData("C(string x) { if (x is null) throw new ArgumentNullException(\"x\"); }")]
    [InlineData("public static C operator +(C a, C x) => throw new ArgumentNullException(\"x\");")]
    [InlineData("int this[string x] => throw new ArgumentNullException(\"x\");")]
    [InlineData("void M() { void Local(string x) => throw new ArgumentNullException(\"x\"); }")]
    [InlineData("Func<string, int> F = x => throw new ArgumentNullException(\"x\");")]
    [InlineData("Func<string, int> F = (string x) => throw new ArgumentNullException(\"x\");")]
    [InlineData("Func<string, int> F = delegate (string x) { throw new ArgumentNullException(\"x\"); };")]
    [InlineData("string P { get => \"\"; set => throw new ArgumentNullException(\"value\"); }")]
    [InlineData("event EventHandler E { add => throw new ArgumentNullException(\"value\"); remove { } }")]
    [InlineData("void M(string x) => throw new ArgumentException(\"bad\", \"x\");")]
    [InlineData("void M(string x) => throw new ArgumentException(\"bad\", paramName: \"x\");")]
    [InlineData("void M(string x) => ArgumentNullException.ThrowIfNull(x, \"x\");")]
    [InlineData("void M(string x) => throw new BadInputException(\"x\");")]
    public void Apply_reports_a_param_name_literal_naming_a_parameter_in_scope(string member)
    {
        var finding = Assert.Single(Run("class C", member));

        Assert.Equal(member.Contains("\"value\"", StringComparison.Ordinal) ? "nameof(value)" : "nameof(x)", finding.Replacement);
    }

    [Fact]
    public void Apply_reads_primary_constructor_parameters()
    {
        var finding = Assert.Single(Run("class P(string x)", "object F = x ?? throw new ArgumentNullException(\"x\");"));

        Assert.Equal("nameof(x)", finding.Replacement);
    }

    [Fact]
    public void Apply_keeps_an_escaped_parameter_name_escaped()
    {
        var finding = Assert.Single(Run("class C", "void M(string @class) => throw new ArgumentNullException(\"class\");"));

        Assert.Equal("nameof(@class)", finding.Replacement);
    }

    [Theory]
    [InlineData("void M(Dictionary<string, int> code) => _ = code[\"code\"];")]
    [InlineData("(string, int) M(int seed) => (\"seed\", seed);")]
    [InlineData("string M(bool on) => on ? \"on\" : \"off\";")]
    [InlineData("void M(string x) => throw new ArgumentNullException(\"other\");")]
    [InlineData("void M(string x) => throw new ArgumentException(\"x\");")]
    [InlineData("void M(string options) => throw new ArgumentNullException(\"options.Url\");")]
    [InlineData("void M(string x) => throw new InvalidOperationException(\"x\");")]
    [InlineData("void M(string x) => throw new ArgumentNullException(nameof(x));")]
    public void Apply_skips_other_literals(string member)
    {
        Assert.Empty(Run("class C", member));
    }

    private static IReadOnlyList<Finding> Run(string type, string member)
    {
        var ctx = MatchFixtures.Context($$"""
            using System;
            using System.Collections.Generic;

            class BadInputException : ArgumentException
            {
                public BadInputException(string paramName) : base("bad", paramName) { }
            }

            {{type}}
            {
                {{member}}
            }
            """);
        PreferNameofPattern.Apply(ctx, MatchFixtures.Id);
        return ctx.Findings;
    }
}
