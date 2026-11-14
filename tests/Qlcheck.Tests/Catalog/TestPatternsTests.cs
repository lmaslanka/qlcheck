using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public class TestPatternsTests
{
    [Fact]
    public void TestCase_ignores_class_without_a_test_suffix()
    {
        var ctx = MatchFixtures.Context("class Foo { }");
        TestPatterns.TestCase(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void TestSignature_ignores_method_without_a_test_attribute()
    {
        var ctx = MatchFixtures.Context("class C { void M() { } }");
        TestPatterns.TestSignature(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void TestCase_recognizes_a_theory_as_a_test_case()
    {
        var ctx = MatchFixtures.Context(
            """
            class WidgetTests
            {
                [Theory]
                [InlineData(1)]
                void M(int value) { }
            }
            """);
        TestPatterns.TestCase(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void TestCase_recognizes_a_fully_qualified_theory_attribute()
    {
        var ctx = MatchFixtures.Context(
            """
            class WidgetTests
            {
                [Xunit.TheoryAttribute]
                [Xunit.InlineData(1)]
                void M(int value) { }
            }
            """);
        TestPatterns.TestCase(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void TestCase_recognizes_nunit_test_case_attributes()
    {
        var ctx = MatchFixtures.Context(
            """
            class WidgetTests
            {
                [TestCase(1)]
                void M(int value) { }
            }
            """);
        TestPatterns.TestCase(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void TestCase_recognizes_mstest_data_test_method_attribute()
    {
        var ctx = MatchFixtures.Context(
            """
            class WidgetTests
            {
                [DataTestMethod]
                void M(int value) { }
            }
            """);
        TestPatterns.TestCase(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void TestCase_recognizes_a_skippable_fact_by_name_convention()
    {
        var ctx = MatchFixtures.Context(
            """
            class WidgetTests
            {
                [SkippableFact]
                void M() { }
            }
            """);
        TestPatterns.TestCase(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void TestCase_still_flags_a_test_class_with_no_test_methods()
    {
        var ctx = MatchFixtures.Context("class WidgetTests { void M() { } }");
        TestPatterns.TestCase(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }
}
