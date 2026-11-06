using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class OverridePatternsTests
{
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
