using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class TestAssertionPatternTests
{
    private const string Libraries = """
        namespace Xunit
        {
            public static class Assert { public static void Equal(int expected, int actual) { } }
        }

        namespace Xunit.Sdk
        {
            public class XunitException : System.Exception { public XunitException(string message) { } }
        }

        namespace Moq
        {
            public class Mock<T> { public void Setup() { } public void Verify() { } }
        }

        namespace FluentAssertions
        {
            public static class Extensions { public static object Should(this object value) => value; }
        }
        """;

    [Theory]
    [InlineData("Xunit.Assert.Equal(1, Value());")]
    [InlineData("new Moq.Mock<C>().Verify();")]
    [InlineData("FluentAssertions.Extensions.Should(Value());")]
    [InlineData("Check();")]
    [InlineData("Outer();")]
    [InlineData("Assert.True(true);")]
    [InlineData("AssertValid();")]
    [InlineData("System.Action check = () => Xunit.Assert.Equal(1, 1); check();")]
    [InlineData("Fail();")]
    public void A_test_that_asserts_is_not_reported(string body)
    {
        Assert.Empty(Findings(body));
    }

    [Theory]
    [InlineData("System.Console.WriteLine(Value());")]
    [InlineData("new Moq.Mock<C>().Setup();")]
    [InlineData("Quiet();")]
    [InlineData("TooDeep();")]
    [InlineData("Loop();")]
    [InlineData("Load();")]
    [InlineData("Crash();")]
    public void A_test_that_never_asserts_is_reported(string body)
    {
        Assert.Single(Findings(body));
    }

    [Fact]
    public void A_method_without_a_test_attribute_is_ignored()
    {
        Assert.Empty(Findings("Quiet();", attribute: "System.Obsolete"));
    }

    private static List<Finding> Findings(string body, string attribute = "Fact")
    {
        var ctx = MatchFixtures.Context($$"""
            {{Libraries}}

            class C
            {
                [{{attribute}}]
                void Test()
                {
                    {{body}}
                }

                int Value() => 1;

                void Check() => Xunit.Assert.Equal(1, Value());

                void Outer() => Middle();

                void Middle() => Check();

                void Quiet() => System.Console.WriteLine(Value());

                void TooDeep() => Outer();

                void Fail() => throw new Xunit.Sdk.XunitException("failed");

                void Crash() => throw new System.InvalidOperationException();

                void Loop() => Again();

                void Again() => Loop();
            }
            """, path: "WidgetTests.cs");
        TestAssertionPattern.Apply(ctx, MatchFixtures.Id);
        return ctx.Findings;
    }
}
