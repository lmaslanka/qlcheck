using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class SqlKeywordWhitespacePatternTests
{
    [Theory]
    [InlineData("\"SELECT id\" + \"FROM t\"", "\"FROM t\"", "\" FROM t\"")]
    [InlineData("\"SELECT * FROM\" + table", "table;", null)]
    [InlineData("\"SELECT a FROM t WHERE a = \" + id + \"AND b = 1\"", "\"AND b = 1\"", "\" AND b = 1\"")]
    [InlineData("$\"SELECT {table}\" + \"FROM t\"", "\"FROM t\"", "\" FROM t\"")]
    [InlineData("\"SELECT id\" + @\"FROM t\"", "@\"FROM t\"", null)]
    public void Apply_reports_a_keyword_glued_to_the_next_piece(string expression, string reported, string? replacement)
    {
        var (source, findings) = Run(expression);

        var finding = Assert.Single(findings);
        Assert.Equal(MatchFixtures.ColumnOfLast(source, reported), finding.Column);
        Assert.Equal(replacement, finding.Replacement);
    }

    [Fact]
    public void Apply_reports_each_junction()
    {
        Assert.Equal(2, Run("\"SELECT id\" + \"FROM t\" + \"WHERE x = 1\"").Findings.Count);
    }

    [Theory]
    [InlineData("\"SELECT id \" + \"FROM t\"")]
    [InlineData("\"SELECT id\" + \" FROM t\"")]
    [InlineData("\"a\" + \"b\"")]
    [InlineData("\"hello\" + table")]
    [InlineData("\"SELECT a FROM t WHERE a=\" + id")]
    [InlineData("\"SELECT a FROM t WHERE a = \" + id + \" AND b = 1\"")]
    [InlineData("new System.Text.StringBuilder().Append(\"SELECT id\").Append(\"FROM t\").ToString()")]
    public void Apply_skips_spaced_pieces_non_sql_and_builders(string expression)
    {
        Assert.Empty(Run(expression).Findings);
    }

    private static (string Source, IReadOnlyList<Finding> Findings) Run(string expression)
    {
        var source = $$"""
            class C
            {
                string M(string table, int id) => {{expression}};
            }
            """;
        var ctx = MatchFixtures.Context(source);
        SqlKeywordWhitespacePattern.Apply(ctx, MatchFixtures.Id);
        return (source, ctx.Findings);
    }
}
