using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Tests;

public sealed class SetValuesTests
{
    [Theory]
    [InlineData("x = A.B;")]
    [InlineData("var s = new S { P = A.B };")]
    [InlineData("F(A.B);")]
    [InlineData("return A.B;")]
    [InlineData("x = A.C | A.B;")]
    [InlineData("x |= A.B;")]
    [InlineData("x = c ? A.B : A.C;")]
    [InlineData("x = (A)(A.B);")]
    [InlineData("var y = A.B;")]
    [InlineData("Func<A> f = () => A.B;")]
    public void IsSet_is_true_for_a_value_being_set(string statement)
    {
        Assert.True(SetValues.IsSet(Target(statement)));
    }

    [Theory]
    [InlineData("var t = x == A.B;")]
    [InlineData("var t = x != A.B;")]
    [InlineData("var t = x.HasFlag(A.B);")]
    [InlineData("x = x & ~A.B;")]
    [InlineData("var t = x is A.B;")]
    [InlineData("var t = x is not A.B;")]
    [InlineData("switch (x) { case A.B: break; }")]
    [InlineData("var t = (x & A.B) != 0;")]
    [InlineData("var t = A.B.ToString();")]
    public void IsSet_is_false_for_a_value_only_tested(string statement)
    {
        Assert.False(SetValues.IsSet(Target(statement)));
    }

    private static ExpressionSyntax Target(string statement)
    {
        var tree = CSharpSyntaxTree.ParseText($$"""
            using System;
            [Flags] enum A { B = 1, C = 2 }
            class S { public A P { get; set; } }
            class K
            {
                A M(A x, bool c)
                {
                    {{statement}}
                    return x;
                }

                static void F(A a) { }
            }
            """);
        return tree.GetRoot().DescendantNodes().OfType<ExpressionSyntax>().First(node => node.ToString() == "A.B");
    }
}
