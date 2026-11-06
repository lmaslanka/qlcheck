using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class UnusedParameterPatternTests
{
    [Theory]
    [InlineData("int Size(int scale, int unused) => scale;")]
    [InlineData("internal int Size(int unused) { return 1; }")]
    [InlineData("internal C(int unused) { Work(); }")]
    [InlineData("void Outer() { int Local(int unused) => 1; Work(); Local(1); }")]
    [InlineData("public int Size(int unused) => 1;", "class")]
    public void An_unread_parameter_is_reported(string member, string kind = "public class")
    {
        var finding = Assert.Single(Run(member, kind));

        Assert.EndsWith("Remove `unused` or use it.", finding.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("public int Size(int unused) => 1;")]
    [InlineData("int Size(int scale) => scale;")]
    [InlineData("int Size(int scale) { var f = () => scale; return f(); }")]
    [InlineData("string Size(int scale) => nameof(scale);")]
    [InlineData("void Size(out int scale) { scale = 1; }")]
    [InlineData("C(int scale) : this(scale, 0) { } C(int a, int b) { Work(a + b); }")]
    [InlineData("protected virtual int Size(int unused) => 1;")]
    [InlineData("int IWork.Run(int unused) => 1;")]
    [InlineData("public int Run(int unused) => 1;", "class", ": IWork")]
    [InlineData("void Handle(object sender, EventArgs e) { Work(); }")]
    [InlineData("[Obsolete] int Size(int unused) => 1;")]
    [InlineData("int Size(int unused) => throw new NotSupportedException();")]
    [InlineData("void Size(int unused) { }")]
    [InlineData("int Size(int _) => 1;")]
    [InlineData("static void Main(string[] args) { Work(); }")]
    [InlineData("int Size(int unused) => 1; void Use() { Func<int, int> f = Size; Work(); }")]
    [InlineData("int Size([CallerMemberName] string unused = \"\") => 1;")]
    public void Dictated_and_used_parameters_are_not_reported(string member, string kind = "public class", string bases = "")
    {
        Assert.Empty(Run(member, kind, bases));
    }

    [Fact]
    public void An_extension_receiver_is_not_reported()
    {
        var ctx = MatchFixtures.Context("static class X { internal static int Size(this string text) => 1; }");
        UnusedParameterPattern.Apply(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    private static IReadOnlyList<Finding> Run(string member, string kind = "public class", string bases = "")
    {
        var ctx = MatchFixtures.Context($$"""
            using System;
            using System.Runtime.CompilerServices;

            interface IWork
            {
                int Run(int value);
            }

            {{kind}} C {{bases}}
            {
                {{member}}

                static void Work(int value = 0)
                {
                }
            }
            """);
        UnusedParameterPattern.Apply(ctx, MatchFixtures.Id);
        return ctx.Findings;
    }
}
