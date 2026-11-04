using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class CommentedCodePatternTests
{
    private const int FirstCommentLine = 7;

    private const int TwoBlocks = 2;

    [Theory]
    [InlineData("// var x = Load(path);")]
    [InlineData("// return value;")]
    [InlineData("/* if (ready) { Start(); } */")]
    [InlineData("// public int Count { get; set; }")]
    public void A_comment_that_parses_as_code_is_reported(string comment)
    {
        Assert.Single(Findings(comment));
    }

    [Theory]
    [InlineData("// Keep the modifier; if it is specific, return early.")]
    [InlineData("// The class is sealed; see the if statement (below).")]
    [InlineData("// TODO: fix this")]
    [InlineData("// https://example.com/a;b")]
    [InlineData("// Load(path)")]
    [InlineData("/// <summary>Returns the value; never null.</summary>")]
    public void A_prose_comment_is_not_reported(string comment)
    {
        Assert.Empty(Findings(comment));
    }

    [Fact]
    public void A_commented_out_method_over_several_lines_is_one_finding()
    {
        var findings = Findings("""
            // int Sum(int a, int b)
            // {
            //     return a + b;
            // }
            """);

        var finding = Assert.Single(findings);
        Assert.Equal(FirstCommentLine, finding.Line);
    }

    [Fact]
    public void Blocks_separated_by_code_are_reported_separately()
    {
        var findings = Findings("""
            // var a = 1;
            Run();
            // var b = 2;
            """);

        Assert.Equal(TwoBlocks, findings.Count);
    }

    [Fact]
    public void Comments_at_different_columns_are_separate_blocks()
    {
        var findings = Findings("""
            Run(); // var a = 1;
            // Explains the next call.
            """);

        Assert.Single(findings);
    }

    private static IReadOnlyList<Finding> Findings(string comments)
    {
        var ctx = MatchFixtures.Context($$"""
            class C
            {
                void Run() { }

                void M()
                {
            {{comments}}
                }
            }
            """);
        CommentedCodePattern.Apply(ctx, MatchFixtures.Id);
        return ctx.Findings;
    }
}
