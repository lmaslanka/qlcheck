using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class OperatorPatternsTests
{
    private const string Equality = """
        public static bool operator ==(T left, T right) => true;
        public static bool operator !=(T left, T right) => false;
        public override bool Equals(object? obj) => true;
        public override int GetHashCode() => 1;
        """;

    private const string Plus = "public static T operator +(T left, T right) => left;";

    [Fact]
    public void NoEqualityOnReference_reports_equality_on_a_class()
    {
        Assert.Single(Run(OperatorPatterns.NoEqualityOnReference, "class", Equality));
    }

    [Theory]
    [InlineData("struct", Equality)]
    [InlineData("class", Plus)]
    public void NoEqualityOnReference_skips_structs_and_other_operators(string kind, string members)
    {
        Assert.Empty(Run(OperatorPatterns.NoEqualityOnReference, kind, members));
    }

    [Theory]
    [InlineData("System.IComparable<T>", "public int CompareTo(T? other) => 0;")]
    [InlineData("IComparable", "public int CompareTo(object? other) => 0;")]
    public void NoEqualityOnReference_skips_a_comparable_class(string comparable, string compareTo)
    {
        var ctx = MatchFixtures.Context($$"""
            using System;

            class T : {{comparable}}
            {
                {{Equality}}
                {{compareTo}}
            }
            """);
        OperatorPatterns.NoEqualityOnReference(ctx, MatchFixtures.Id);

        Assert.Empty(ctx.Findings);
    }

    [Theory]
    [InlineData("struct", Plus)]
    [InlineData("class", "public static T operator %(T left, T right) => left;")]
    public void OperatorsConsistent_reports_arithmetic_without_equality(string kind, string members)
    {
        var finding = Assert.Single(Run(OperatorPatterns.OperatorsConsistent, kind, members));

        Assert.Contains("but not `==`", finding.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("struct", Plus + Equality)]
    [InlineData("struct", "public static T operator -(T value) => value;")]
    [InlineData("record struct", Plus)]
    [InlineData("struct", "public static T operator <<(T value, int count) => value;")]
    public void OperatorsConsistent_skips_types_with_equality_unary_and_records(string kind, string members)
    {
        Assert.Empty(Run(OperatorPatterns.OperatorsConsistent, kind, members));
    }

    private static IReadOnlyList<Finding> Run(Action<WalkContext, string> apply, string kind, string members)
    {
        var ctx = MatchFixtures.Context($$"""
            {{kind}} T
            {
                {{members}}
            }
            """);
        apply(ctx, MatchFixtures.Id);
        return ctx.Findings;
    }
}
