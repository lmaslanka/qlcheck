using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class StaticCandidatePatternTests
{
    [Theory]
    [InlineData("int Twice(int value) => value * 2;")]
    [InlineData("internal int Twice(int value) { return Helper(value); }")]
    [InlineData("int Limit => 10;")]
    [InlineData("int Limit { get { return Constant; } }")]
    [InlineData("public int Twice(int value) => value * 2;", "class")]
    public void A_member_that_never_touches_this_is_reported(string member, string kind = "public class")
    {
        var finding = Assert.Single(Run(member, kind));

        Assert.EndsWith("Make it `static`.", finding.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("int Size() => count;")]
    [InlineData("int Size() => Count();")]
    [InlineData("int Size() => this.count;")]
    [InlineData("int Size() { Func<int> read = () => count; return read(); }")]
    [InlineData("Type Kind() => GetType();")]
    [InlineData("int Limit { get; set; }")]
    [InlineData("int Limit { get => 1; set => count = value; }")]
    [InlineData("public int Twice(int value) => value * 2;")]
    [InlineData("protected virtual int Twice(int value) => value * 2;")]
    [InlineData("public override string ToString() => \"c\";")]
    [InlineData("int IWork.Run(int value) => value;")]
    [InlineData("[Obsolete] int Twice(int value) => value * 2;")]
    [InlineData("void Nothing() { }")]
    [InlineData("int Fail() => throw new InvalidOperationException();")]
    [InlineData("static int Twice(int value) => value * 2;")]
    public void Members_that_use_this_or_cannot_be_static_are_not_reported(string member, string kind = "public class")
    {
        Assert.Empty(Run(member, kind));
    }

    [Fact]
    public void Implicit_interface_implementation_is_not_reported()
    {
        Assert.Empty(Run("public int Run(int value) => value;", "class", ": IWork"));
    }

    [Fact]
    public void A_member_reading_a_primary_constructor_parameter_is_not_reported()
    {
        var ctx = MatchFixtures.Context("class Box(int size) { int Twice() => size * 2; }");
        StaticCandidatePattern.Apply(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void Public_controller_action_is_not_reported()
    {
        var ctx = MatchFixtures.Context("class HomeController { public int Index() => 1; }");
        StaticCandidatePattern.Apply(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    private static IReadOnlyList<Finding> Run(string member, string kind = "public class", string bases = "")
    {
        var ctx = MatchFixtures.Context($$"""
            using System;

            interface IWork
            {
                int Run(int value);
            }

            {{kind}} C {{bases}}
            {
                private const int Constant = 1;

                private int count;

                {{member}}

                private int Count() => count;

                private static int Helper(int value) => value;
            }
            """);
        StaticCandidatePattern.Apply(ctx, MatchFixtures.Id);
        return ctx.Findings.Where(finding => finding.Line == 14).ToList();
    }
}
