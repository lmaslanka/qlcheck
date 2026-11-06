using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class BranchPatternsTests
{
    private const int TwoFindings = 2;

    [Fact]
    public void NestedBlock_reports_a_bare_block_with_statements()
    {
        Assert.Single(Run(BranchPatterns.NestedBlock, "var a = 1; { var b = a; }"));
    }

    [Theory]
    [InlineData("{ }")]
    [InlineData("if (flag) { return; }")]
    [InlineData("switch (value) { case 1: { break; } }")]
    [InlineData("lock (this) { return; }")]
    public void NestedBlock_skips_empty_and_owned_blocks(string statements)
    {
        Assert.Empty(Run(BranchPatterns.NestedBlock, statements));
    }

    [Fact]
    public void IdenticalBranch_reports_a_repeated_branch_in_an_else_if_chain()
    {
        const string Chain = """
            if (value == 1) { Work(1); Work(2); }
            else if (value == 2) { Work(3); }
            else if (value == 3) { Work(1); Work(2); }
            """;

        var finding = Assert.Single(Run(BranchPatterns.IdenticalBranch, Chain));

        Assert.Equal(7, finding.Line);
        Assert.EndsWith("It repeats the branch at line 5.", finding.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void IdenticalBranch_reports_a_repeated_switch_section()
    {
        const string Switch = """
            switch (value)
            {
                case 1: Work(1); Work(2); break;
                case 2: Work(3); break;
                default: Work(1); Work(2); break;
            }
            """;

        Assert.Single(Run(BranchPatterns.IdenticalBranch, Switch));
    }

    [Fact]
    public void IdenticalBranch_reports_one_statement_branches_when_all_are_the_same()
    {
        const string Chain = "if (value == 1) { Work(1); } else if (value == 2) { Work(1); } else { Work(1); }";

        Assert.Equal(TwoFindings, Run(BranchPatterns.IdenticalBranch, Chain).Count);
    }

    [Theory]
    [InlineData("if (value == 1) { Work(1); } else if (value == 2) { Work(2); } else { Work(1); }")]
    [InlineData("if (value == 1) { Work(1); Work(2); } else { Work(1); Work(2); }")]
    [InlineData("if (value == 1) { Work(3); } else if (value == 2) { Work(1); Work(2); } else { Work(1); Work(2); }")]
    [InlineData("switch (value) { case 1: Work(1); break; case 2: Work(2); break; default: Work(1); break; }")]
    [InlineData("switch (value) { case 1: Work(1); Work(2); break; default: Work(1); Work(2); break; }")]
    public void IdenticalBranch_skips_short_pairs_and_single_if_else(string statements)
    {
        Assert.Empty(Run(BranchPatterns.IdenticalBranch, statements));
    }

    [Fact]
    public void IdenticalCondition_reports_a_repeated_condition_in_a_chain()
    {
        var finding = Assert.Single(Run(BranchPatterns.IdenticalCondition, "if (value == 1) { Work(1); }\nelse if (flag) { Work(2); }\nelse if (value == 1) { Work(3); }"));

        Assert.EndsWith("Line 5 tests it already.", finding.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("if (value == 1) { Work(1); } if (value == 1) { Work(2); }")]
    [InlineData("if (value == 1) { Work(1); } else if (value == 2) { Work(2); }")]
    [InlineData("if (value == 1) { if (value == 1) { Work(1); } }")]
    public void IdenticalCondition_skips_conditions_outside_one_chain(string statements)
    {
        Assert.Empty(Run(BranchPatterns.IdenticalCondition, statements));
    }

    [Fact]
    public void EmptyDefault_reports_a_default_holding_only_break()
    {
        Assert.Single(Run(BranchPatterns.EmptyDefault, "switch (value) { case 1: Work(1); break; default: break; }"));
    }

    [Theory]
    [InlineData("switch (value) { case 1: Work(1); break; default: Work(2); break; }")]
    [InlineData("switch (value) { case 1: Work(1); break; default: // nothing else to do\n break; }")]
    [InlineData("switch (value) { case 1: default: break; }")]
    public void EmptyDefault_skips_defaults_that_do_or_say_something(string statements)
    {
        Assert.Empty(Run(BranchPatterns.EmptyDefault, statements));
    }

    [Fact]
    public void FallthroughToDefault_reports_each_case_beside_default()
    {
        Assert.Equal(TwoFindings, Run(BranchPatterns.FallthroughToDefault, "switch (value) { case 1: Work(1); break; case 2: case 3: default: Work(2); break; }").Count);
    }

    [Fact]
    public void FallthroughToDefault_skips_cases_in_other_sections()
    {
        Assert.Empty(Run(BranchPatterns.FallthroughToDefault, "switch (value) { case 1: case 2: Work(1); break; default: Work(2); break; }"));
    }

    private static IReadOnlyList<Finding> Run(Action<WalkContext, string> apply, string statements)
    {
        var ctx = MatchFixtures.Context($$"""
            class C
            {
                void M(bool flag, int value)
                {
                    {{statements}}
                }

                void Work(int step)
                {
                }
            }
            """);
        apply(ctx, MatchFixtures.Id);
        return ctx.Findings;
    }
}
