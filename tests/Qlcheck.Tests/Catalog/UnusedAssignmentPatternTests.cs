using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class UnusedAssignmentPatternTests
{
    [Theory]
    [InlineData("var total = Compute(); total = 2; return total;", 1)]
    [InlineData("var total = 1; total = Compute(); Use(total); total = 3; return 0;", 1)]
    [InlineData("int total; if (flag) { total = Compute(); } else { total = 2; } total = 4; return total;", 2)]
    [InlineData("var total = Compute(); for (var i = 0; i < 3; i++) { total = i; } return 0;", 2)]
    public void Overwritten_and_never_read_stores_are_reported(string body, int count)
    {
        var findings = Run(body);

        Assert.Equal(count, findings.Count);
        Assert.All(findings, finding => Assert.EndsWith("Nothing reads this value; remove the assignment.", finding.Message, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("var total = Compute(); if (flag) { return total; } total = 2; return total;")]
    [InlineData("var total = 0; total = Compute(); return total;")]
    [InlineData("var name = string.Empty; name = Text(); return name.Length;")]
    [InlineData("var total = Compute(); total += 1; return 0;")]
    [InlineData("var total = Compute(); total++; return 0;")]
    [InlineData("var total = Compute(); Change(ref total); return 0;")]
    [InlineData("var total = Compute(); int.TryParse(\"1\", out total); return total;")]
    [InlineData("var total = Compute(); Func<int> read = () => total; total = 2; return read();")]
    [InlineData("var total = Compute(); try { total = Compute(); Use(1); } catch (Exception) { Use(total); } return 0;")]
    [InlineData("var total = Compute(); try { total = 2; } finally { Use(total); } return 0;")]
    [InlineData("var total = Compute(); while (total < 10) { total = total + Compute(); } return total;")]
    [InlineData("foreach (var item in new[] { 1 }) { Use(1); } return 0;")]
    [InlineData("var unused = Compute(); return 0;")]
    [InlineData("var limit = Compute(); var big = from x in new[] { 1 } where x > limit select x; limit = 2; return big.Count();")]
    [InlineData("using var stream = new MemoryStream(); return 0;")]
    [InlineData("var total = Compute(); try { Use(1); total = 2; } catch (InvalidOperationException) { } return total;")]
    [InlineData("var total = Compute(); try { Use(1); total = 2; } catch (InvalidOperationException) when (flag) { } return total;")]
    public void Read_and_opaque_stores_are_not_reported(string body)
    {
        Assert.Empty(Run(body));
    }

    private static IReadOnlyList<Finding> Run(string body)
    {
        var ctx = MatchFixtures.Context($$"""
            using System;
            using System.IO;
            using System.Linq;

            class C
            {
                int M(bool flag)
                {
                    {{body}}
                }

                static int Compute() => 1;

                static string Text() => "a";

                static void Use(int value)
                {
                }

                static void Change(ref int value)
                {
                }
            }
            """);
        UnusedAssignmentPattern.Apply(ctx, MatchFixtures.Id);
        return ctx.Findings;
    }
}
