using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public class AssertPatternsTests
{
    [Fact]
    public void AssertArgumentOrder_reports_a_literal_in_the_actual_position()
    {
        var ctx = MatchFixtures.Context(
            """
            class Assert { public static void AreEqual(object expected, object actual) { } }
            class C { void M(int actual) { Assert.AreEqual(actual, 5); } }
            """);
        AssertPatterns.AssertArgumentOrder(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void AssertArgumentOrder_ignores_correct_order()
    {
        var ctx = MatchFixtures.Context(
            """
            class Assert { public static void AreEqual(object expected, object actual) { } }
            class C { void M(int actual) { Assert.AreEqual(5, actual); } }
            """);
        AssertPatterns.AssertArgumentOrder(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void AssertArgumentOrder_ignores_an_unrelated_are_equal_method()
    {
        var ctx = MatchFixtures.Context(
            """
            class Comparer { public static void AreEqual(object a, object b) { } }
            class C { void M(int actual) { Comparer.AreEqual(actual, 5); } }
            """);
        AssertPatterns.AssertArgumentOrder(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void AssertNoSideEffect_reports_a_call_inside_debug_assert()
    {
        var ctx = MatchFixtures.Context(
            """
            class Debug { public static void Assert(bool condition) { } }
            class C { bool Compute() => true; void M() { Debug.Assert(Compute()); } }
            """);
        AssertPatterns.AssertNoSideEffect(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void AssertNoSideEffect_ignores_a_plain_field_condition()
    {
        var ctx = MatchFixtures.Context(
            """
            class Debug { public static void Assert(bool condition) { } }
            class C { bool flag; void M() { Debug.Assert(flag); } }
            """);
        AssertPatterns.AssertNoSideEffect(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void AssertNoSideEffect_ignores_an_unrelated_assert_method()
    {
        var ctx = MatchFixtures.Context(
            """
            class Assert { public static void Assert(bool condition) { } }
            class C { bool Compute() => true; void M() { Assert.Assert(Compute()); } }
            """);
        AssertPatterns.AssertNoSideEffect(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void CompleteAssertion_reports_debug_assert_with_no_message()
    {
        var ctx = MatchFixtures.Context(
            """
            class Debug { public static void Assert(bool condition) { } public static void Assert(bool condition, string message) { } }
            class C { bool flag; void M() { Debug.Assert(flag); } }
            """);
        AssertPatterns.CompleteAssertion(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void CompleteAssertion_ignores_debug_assert_with_a_message()
    {
        var ctx = MatchFixtures.Context(
            """
            class Debug { public static void Assert(bool condition) { } public static void Assert(bool condition, string message) { } }
            class C { bool flag; void M() { Debug.Assert(flag, "must hold"); } }
            """);
        AssertPatterns.CompleteAssertion(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void NoBooleanLiteralAssert_reports_a_literal_true_argument()
    {
        var ctx = MatchFixtures.Context(
            """
            class Assert { public static void True(bool condition) { } }
            class C { void M() { Assert.True(true); } }
            """);
        AssertPatterns.NoBooleanLiteralAssert(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void NoBooleanLiteralAssert_ignores_a_variable_argument()
    {
        var ctx = MatchFixtures.Context(
            """
            class Assert { public static void True(bool condition) { } }
            class C { bool flag; void M() { Assert.True(flag); } }
            """);
        AssertPatterns.NoBooleanLiteralAssert(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void NoBooleanLiteralAssert_ignores_an_unrelated_true_method()
    {
        var ctx = MatchFixtures.Context(
            """
            class Flag { public static void True(bool condition) { } }
            class C { void M() { Flag.True(true); } }
            """);
        AssertPatterns.NoBooleanLiteralAssert(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }
}
