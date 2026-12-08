using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class EqualityPatternsTests
{
    private const string NanMessage = "A comparison with `NaN` is always false (`!=` always true), even when the value is `NaN`. Use `double.IsNaN(x)` or `float.IsNaN(x)`.";

    [Theory]
    [InlineData("var r = ratio == 0.5;")]
    [InlineData("var r = ratio != other;")]
    [InlineData("var r = single == 1f;")]
    [InlineData("var r = count == ratio;")]
    public void FloatEquality_reports_equality_on_floating_point(string statement)
    {
        Assert.Single(Run(EqualityPatterns.FloatEquality, statement));
    }

    [Theory]
    [InlineData("var r = count == 1;")]
    [InlineData("var r = ratio < 0.5;")]
    [InlineData("var r = amount == 1m;")]
    public void FloatEquality_skips_other_types_and_operators(string statement)
    {
        Assert.Empty(Run(EqualityPatterns.FloatEquality, statement));
    }

    [Theory]
    [InlineData("var r = ratio == double.NaN;", "double.IsNaN(ratio)")]
    [InlineData("var r = ratio != double.NaN;", "!double.IsNaN(ratio)")]
    [InlineData("var r = single == float.NaN;", "float.IsNaN(single)")]
    [InlineData("var r = double.NaN == ratio;", "double.IsNaN(ratio)")]
    [InlineData("var r = ratio == 0.0 / 0.0;", "double.IsNaN(ratio)")]
    public void FloatEquality_gives_nan_comparisons_their_own_message_and_an_is_nan_replacement(string statement, string replacement)
    {
        var finding = Assert.Single(Run(EqualityPatterns.FloatEquality, statement));

        Assert.Equal(NanMessage, finding.Message);
        Assert.Equal(replacement, finding.Replacement);
    }

    [Fact]
    public void FloatEquality_reads_a_named_nan_constant()
    {
        var finding = Assert.Single(RunMembers(EqualityPatterns.FloatEquality, "class C", """
            const double Missing = double.NaN;

            bool M(double x) => x == Missing;
            """));

        Assert.Equal("double.IsNaN(x)", finding.Replacement);
    }

    [Fact]
    public void FloatEquality_gives_no_replacement_when_both_sides_are_constant()
    {
        var finding = Assert.Single(Run(EqualityPatterns.FloatEquality, "var r = double.NaN == double.NaN;"));

        Assert.Equal(NanMessage, finding.Message);
        Assert.Null(finding.Replacement);
    }

    [Fact]
    public void FloatEquality_keeps_the_tolerance_advice_for_other_comparisons()
    {
        var finding = Assert.Single(Run(EqualityPatterns.FloatEquality, "var r = ratio == 0.5;"));

        Assert.EndsWith("Compare the difference with a tolerance instead.", finding.Message, StringComparison.Ordinal);
        Assert.Null(finding.Replacement);
    }

    [Theory]
    [InlineData("var r = ratio is double.NaN;")]
    [InlineData("var r = ratio < double.NaN;")]
    public void FloatEquality_leaves_nan_patterns_and_relational_operators_alone(string statement)
    {
        Assert.Empty(Run(EqualityPatterns.FloatEquality, statement));
    }

    [Theory]
    [InlineData("var r = name == null || name.Length == 0;", "Use `string.IsNullOrEmpty(name)`.")]
    [InlineData("var r = name is null || name == \"\";", "Use `string.IsNullOrEmpty(name)`.")]
    [InlineData("var r = name == null || name == string.Empty;", "Use `string.IsNullOrEmpty(name)`.")]
    [InlineData("var r = name != null && name.Length > 0;", "Use `!string.IsNullOrEmpty(name)`.")]
    [InlineData("var r = name is not null && name != \"\";", "Use `!string.IsNullOrEmpty(name)`.")]
    public void PreferIsNullOrEmpty_reports_a_null_and_empty_check(string statement, string advice)
    {
        var finding = Assert.Single(Run(EqualityPatterns.PreferIsNullOrEmpty, statement));

        Assert.EndsWith(advice, finding.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("var r = name == null || other.Length == 0;")]
    [InlineData("var r = name == null && name.Length == 0;")]
    [InlineData("var r = items == null || items.Length == 0;")]
    [InlineData("var r = name == null || name.Length == 1;")]
    public void PreferIsNullOrEmpty_skips_other_checks(string statement)
    {
        Assert.Empty(Run(EqualityPatterns.PreferIsNullOrEmpty, statement));
    }

    [Theory]
    [InlineData("public override bool Equals(object? obj) => base.Equals(obj);")]
    [InlineData("public override int GetHashCode() => base.GetHashCode() ^ 1;")]
    public void NoBaseEquals_reports_object_equality_called_from_an_override(string member)
    {
        Assert.Single(RunMembers(EqualityPatterns.NoBaseEquals, "class Box", member));
    }

    [Theory]
    [InlineData("class Box : Valued", "public override bool Equals(object? obj) => base.Equals(obj);")]
    [InlineData("class Box", "public bool Same(object? obj) => base.Equals(obj);")]
    [InlineData("class Box", "public override bool Equals(object? obj) => ReferenceEquals(this, obj);")]
    public void NoBaseEquals_skips_value_bases_and_other_methods(string type, string member)
    {
        Assert.Empty(RunMembers(EqualityPatterns.NoBaseEquals, type, member));
    }

    [Theory]
    [InlineData("class Box", "public bool Equals(Box? other) => true;")]
    [InlineData("struct Box", "public bool Equals(Box other) => true;")]
    public void TypedEqualsInterface_reports_equals_without_iequatable(string type, string member)
    {
        var finding = Assert.Single(RunMembers(EqualityPatterns.TypedEqualsInterface, type, member));

        Assert.EndsWith("Implement `IEquatable<Box>`.", finding.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("class Box : IEquatable<Box>", "public bool Equals(Box? other) => true;")]
    [InlineData("class Box", "public bool Equals(string? other) => true;")]
    [InlineData("class Box", "private bool Equals(Box? other) => true;")]
    [InlineData("record Box", "public virtual bool Equals(Box? other) => true;")]
    public void TypedEqualsInterface_skips_equatable_records_and_other_overloads(string type, string member)
    {
        Assert.Empty(RunMembers(EqualityPatterns.TypedEqualsInterface, type, member));
    }

    [Theory]
    [InlineData("bool M(Valued a, Valued b) => a == b;")]
    [InlineData("bool M(Derived a, object b) => a != b;")]
    [InlineData("bool M(object a, Valued b) => a == b;")]
    public void UseEqualsNotOperator_reports_reference_equality_on_a_type_with_equals(string member)
    {
        var finding = Assert.Single(RunMembers(EqualityPatterns.UseEqualsNotOperator, "class Box", member));

        Assert.Contains("overrides `Equals`", finding.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("bool M(Valued a) => a == null;")]
    [InlineData("bool M(Box a, Box b) => a == b;")]
    [InlineData("bool M(string a, string b) => a == b;")]
    [InlineData("bool M(Type a, Type b) => a == b;")]
    [InlineData("bool M(object a, object b) => a == b;")]
    [InlineData("bool M(int a, int b) => a == b;")]
    public void UseEqualsNotOperator_skips_null_identity_types_and_operators(string member)
    {
        Assert.Empty(RunMembers(EqualityPatterns.UseEqualsNotOperator, "class Box", member));
    }

    private static IReadOnlyList<Finding> Run(Action<WalkContext, string> apply, string statement) =>
        RunMembers(apply, "class C", $$"""
            void M(double ratio, double other, float single, int count, decimal amount, string? name, int[]? items)
            {
                {{statement}}
            }
            """);

    private static IReadOnlyList<Finding> RunMembers(Action<WalkContext, string> apply, string type, string members)
    {
        var ctx = MatchFixtures.Context($$"""
            using System;

            class Valued
            {
                public override bool Equals(object? obj) => obj is Valued;

                public override int GetHashCode() => 1;
            }

            class Derived : Valued
            {
            }

            {{type}}
            {
                {{members}}
            }
            """);
        apply(ctx, MatchFixtures.Id);
        return ctx.Findings;
    }
}
