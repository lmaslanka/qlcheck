using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class UnreadPrivateFieldPatternTests
{
    [Theory]
    [InlineData("private int count; void M() { count = 1; }")]
    [InlineData("int count = 3;")]
    [InlineData("private int count; void M() { this.count = 1; count++; count += 2; }")]
    [InlineData("private int count; void M() { int.TryParse(\"1\", out count); }")]
    [InlineData("private int count;")]
    public void A_field_nothing_reads_is_reported(string members)
    {
        var finding = Assert.Single(Run(members));

        Assert.EndsWith("Nothing reads it; remove it and its assignments.", finding.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("private int count; int M() => count;")]
    [InlineData("private int count; int M() => count++;")]
    [InlineData("private int count; int M() { return count += 1; }")]
    [InlineData("private int count; void M() { Touch(ref count); }")]
    [InlineData("private int count; void M(C other) { other.count = count; }")]
    [InlineData("public int count; void M() { count = 1; }")]
    [InlineData("private const int Count = 1;")]
    [InlineData("[Obsolete] private int count;")]
    [InlineData("private readonly MemoryStream stream = new();")]
    [InlineData("private string name = \"a\"; string M() => nameof(name);")]
    public void Read_public_const_attributed_and_disposable_fields_are_not_reported(string members)
    {
        Assert.Empty(Run(members));
    }

    [Fact]
    public void A_read_in_another_part_of_the_type_counts()
    {
        var ctx = MatchFixtures.Context("partial class C { private int count = 1; } partial class C { int M() => count; }");
        UnreadPrivateFieldPattern.Apply(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    private static IReadOnlyList<Finding> Run(string members)
    {
        var ctx = MatchFixtures.Context($$"""
            using System;
            using System.IO;

            class C
            {
                {{members}}

                static void Touch(ref int value)
                {
                }
            }
            """);
        UnreadPrivateFieldPattern.Apply(ctx, MatchFixtures.Id);
        return ctx.Findings;
    }
}
