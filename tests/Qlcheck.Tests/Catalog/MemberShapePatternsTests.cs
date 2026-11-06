using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class MemberShapePatternsTests
{
    [Theory]
    [InlineData("public int GetCount() => 1;")]
    [InlineData("internal string GetName() { return \"a\"; }")]
    [InlineData("public static int GetLimit() => 2;")]
    public void PreferProperty_reports_a_parameterless_getter(string member)
    {
        var finding = Assert.Single(Run(MemberShapePatterns.PreferProperty, member));

        Assert.Contains("a property", finding.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("int GetCount() => 1;")]
    [InlineData("public int GetCount(int extra) => extra;")]
    [InlineData("public T GetValue<T>() => default!;")]
    [InlineData("public void GetReady() { }")]
    [InlineData("public int[] GetItems() => [];")]
    [InlineData("public Task<int> GetCountAsync() => Task.FromResult(1);")]
    [InlineData("public IEnumerable<int> GetNumbers() { yield return 1; }")]
    [InlineData("public override int GetHashCode() => 1;")]
    [InlineData("public IEnumerator<int> GetEnumerator() => null!;")]
    [InlineData("public int Getter() => 1;")]
    [InlineData("public int Size() => 1;")]
    [InlineData("public int GetValue() => 1; public int Value => 2;")]
    public void PreferProperty_skips_other_methods(string member)
    {
        Assert.Empty(Run(MemberShapePatterns.PreferProperty, member));
    }

    [Fact]
    public void PreferProperty_reports_the_interface_method_and_not_its_implementation()
    {
        var finding = Assert.Single(Run(MemberShapePatterns.PreferProperty, "public int GetId() => 1;\n} interface IHasId {\nint GetId();", ": IHasId"));

        Assert.Equal(9, finding.Line);
    }

    [Fact]
    public void PropertyNotGetMethod_reports_a_property_beside_its_get_method()
    {
        var finding = Assert.Single(Run(MemberShapePatterns.PropertyNotGetMethod, "public int Value => 1; public int GetValue(int scale) => scale;"));

        Assert.EndsWith("Rename it or the method `GetValue`.", finding.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("public int Value => 1; public int ReadValue() => 1;")]
    [InlineData("public int Value => 1;")]
    public void PropertyNotGetMethod_skips_other_names(string members)
    {
        Assert.Empty(Run(MemberShapePatterns.PropertyNotGetMethod, members));
    }

    [Theory]
    [InlineData("public override string ToString() => null!;")]
    [InlineData("public override string ToString() { if (flag) { return \"a\"; } return null!; }")]
    [InlineData("public override string ToString() => default!;")]
    public void ToStringNotNull_reports_a_null_return(string member)
    {
        Assert.Single(Run(MemberShapePatterns.ToStringNotNull, "bool flag; " + member));
    }

    [Theory]
    [InlineData("public override string ToString() => \"a\";")]
    [InlineData("public override string ToString() { Func<string?> f = () => null; return f() ?? \"\"; }")]
    [InlineData("public string? Describe() => null;")]
    public void ToStringNotNull_skips_other_returns_and_methods(string member)
    {
        Assert.Empty(Run(MemberShapePatterns.ToStringNotNull, member));
    }

    private static IReadOnlyList<Finding> Run(Action<WalkContext, string> apply, string members, string bases = "")
    {
        var ctx = MatchFixtures.Context($$"""
            using System;
            using System.Collections.Generic;
            using System.Threading.Tasks;

            class C {{bases}}
            {
                {{members}}
            }
            """);
        apply(ctx, MatchFixtures.Id);
        return ctx.Findings;
    }
}
