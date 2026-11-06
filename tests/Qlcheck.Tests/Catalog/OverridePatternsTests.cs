using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class OverridePatternsTests
{
    private const string VirtualMembers = "public virtual int Size(int scale) => scale; public virtual void Log(int[] values) { }";

    [Theory]
    [InlineData("public virtual void Log(params int[] values) { }", "public override void Log(int[] values) { }", "Add `params`")]
    [InlineData("public virtual void Log(int[] values) { }", "public override void Log(params int[] values) { }", "Remove `params`")]
    public void ParamsOnOverride_reports_a_params_mismatch(string baseMember, string member, string advice)
    {
        var finding = Assert.Single(Run(OverridePatterns.ParamsOnOverride, baseMember, member));

        Assert.Contains(advice, finding.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("public virtual void Log(params int[] values) { }", "public override void Log(params int[] values) { }")]
    [InlineData("public virtual void Log(int[] values) { }", "public override void Log(int[] values) { }")]
    [InlineData("public virtual void Log(int[] values) { }", "public void Log(params int[] values, int extra) { }")]
    public void ParamsOnOverride_skips_matching_params(string baseMember, string member)
    {
        Assert.Empty(Run(OverridePatterns.ParamsOnOverride, baseMember, member));
    }

    [Theory]
    [InlineData("public override int Size(int scale) => base.Size(scale);")]
    [InlineData("public override int Size(int scale) { return base.Size(scale); }")]
    [InlineData("public override void Log(int[] values) { base.Log(values); }")]
    public void OverrideDoesMore_reports_an_override_that_only_calls_the_base(string member)
    {
        Assert.Single(Run(OverridePatterns.OverrideDoesMore, VirtualMembers, member));
    }

    [Theory]
    [InlineData("public override int Size(int scale) => base.Size(scale + 1);")]
    [InlineData("public override int Size(int scale) => base.Size(2);")]
    [InlineData("public override int Size(int scale) { Log([]); return base.Size(scale); }")]
    [InlineData("public sealed override int Size(int scale) => base.Size(scale);")]
    [InlineData("[System.Obsolete] public override int Size(int scale) => base.Size(scale);")]
    [InlineData("public override int Size(int scale = 3) => base.Size(scale);")]
    [InlineData("public override int GetHashCode() => base.GetHashCode();")]
    [InlineData("public override string ToString() => base.ToString() + \"!\";")]
    public void OverrideDoesMore_skips_overrides_that_do_something(string member)
    {
        Assert.Empty(Run(OverridePatterns.OverrideDoesMore, VirtualMembers, member));
    }

    [Theory]
    [InlineData("public virtual int Size(int scale = 1) => scale;", "public override int Size(int scale = 2) => scale;", "default is `1`")]
    [InlineData("public virtual int Size(int scale) => scale;", "public override int Size(int scale = 2) => scale;", "has no default")]
    [InlineData("public virtual int Size(int scale = 1) => scale;", "public override int Size(int scale) => scale;", "default is `1`")]
    [InlineData("public virtual string Name(string text = \"a\") => text;", "public override string Name(string text = \"b\") => text;", "default is `\"a\"`")]
    public void OverrideKeepsDefaults_reports_a_changed_default(string baseMember, string member, string detail)
    {
        var finding = Assert.Single(Run(OverridePatterns.OverrideKeepsDefaults, baseMember, member));

        Assert.Contains(detail, finding.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("public virtual int Size(int scale = 1) => scale;", "public override int Size(int scale = 1) => scale;")]
    [InlineData("public virtual int Size(int scale) => scale;", "public override int Size(int scale) => scale;")]
    public void OverrideKeepsDefaults_skips_kept_defaults(string baseMember, string member)
    {
        Assert.Empty(Run(OverridePatterns.OverrideKeepsDefaults, baseMember, member));
    }

    [Theory]
    [InlineData("public int Size(int scale) => scale;", "private new int Size(int scale) => scale;", "public `Base.Size`")]
    [InlineData("protected int Size(int scale) => scale;", "private new int Size(int scale) => scale;", "protected `Base.Size`")]
    [InlineData("public int Count => 1;", "internal new int Count => 2;", "public `Base.Count`")]
    public void NoNarrowVisibility_reports_a_narrower_hiding_member(string baseMember, string member, string detail)
    {
        var finding = Assert.Single(Run(OverridePatterns.NoNarrowVisibility, baseMember, member));

        Assert.Contains(detail, finding.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("public int Size(int scale) => scale;", "public new int Size(int scale) => scale;")]
    [InlineData("public int Size(int scale) => scale;", "private int Size(string scale) => 1;")]
    [InlineData("private int Size(int scale) => scale;", "private int Size(int scale) => scale;")]
    [InlineData("protected int Size(int scale) => scale;", "internal new int Size(int scale) => scale;")]
    [InlineData("public virtual int Size(int scale) => scale;", "public override int Size(int scale) => scale;")]
    public void NoNarrowVisibility_skips_same_or_wider_and_unrelated_members(string baseMember, string member)
    {
        Assert.Empty(Run(OverridePatterns.NoNarrowVisibility, baseMember, member));
    }

    private static IReadOnlyList<Finding> Run(Action<WalkContext, string> apply, string baseMember, string member)
    {
        var ctx = MatchFixtures.Context($$"""
            class Base
            {
                {{baseMember}}
            }

            class Derived : Base
            {
                {{member}}
            }
            """);
        apply(ctx, MatchFixtures.Id);
        return ctx.Findings;
    }
}
