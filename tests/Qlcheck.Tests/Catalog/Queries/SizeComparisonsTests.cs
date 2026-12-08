using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Tests;

public sealed class SizeComparisonsTests
{
    [Theory]
    [InlineData("s > 0", "NotEmpty")]
    [InlineData("s != 0", "NotEmpty")]
    [InlineData("s >= 1", "NotEmpty")]
    [InlineData("0 < s", "NotEmpty")]
    [InlineData("0 != s", "NotEmpty")]
    [InlineData("1 <= s", "NotEmpty")]
    [InlineData("s == 0", "Empty")]
    [InlineData("s < 1", "Empty")]
    [InlineData("s <= 0", "Empty")]
    [InlineData("0 == s", "Empty")]
    [InlineData("1 > s", "Empty")]
    [InlineData("0 >= s", "Empty")]
    [InlineData("s >= 0", "AlwaysTrue")]
    [InlineData("0 <= s", "AlwaysTrue")]
    [InlineData("s < 0", "AlwaysFalse")]
    [InlineData("0 > s", "AlwaysFalse")]
    [InlineData("(s) > (0)", "NotEmpty")]
    public void Read_classifies_a_comparison_with_zero_or_one(string comparison, string kind)
    {
        var test = SizeComparisons.Read(Binary(comparison));

        Assert.NotNull(test);
        Assert.Equal(kind, test.Kind.ToString());
        Assert.Equal("s", test.Size.ToString());
    }

    [Theory]
    [InlineData("s > 1")]
    [InlineData("s == 2")]
    [InlineData("s > t")]
    [InlineData("0 == 0")]
    public void Read_ignores_other_comparisons(string comparison)
    {
        Assert.Null(SizeComparisons.Read(Binary(comparison)));
    }

    private static BinaryExpressionSyntax Binary(string comparison) =>
        Assert.IsType<BinaryExpressionSyntax>(Microsoft.CodeAnalysis.CSharp.SyntaxFactory.ParseExpression(comparison));
}
