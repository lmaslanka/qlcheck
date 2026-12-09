using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public class SwitchPatternCandidateTests
{
    private const string ReturnSwitch = """
        class C
        {
            int M(int x)
            {
                switch (x)
                {
                    case 1:
                        return 10;
                    default:
                        return 0;
                }
            }
        }
        """;

    private static IReadOnlyList<Finding> Run(string source, string tfms = "", string? langVersion = null)
    {
        var ctx = MatchFixtures.Context(source, targetFrameworks: tfms.Split(';', StringSplitOptions.RemoveEmptyEntries), properties: MatchFixtures.Properties(langVersion));
        SwitchPatternCandidate.Apply(ctx, MatchFixtures.Id);
        return ctx.Findings;
    }

    // A switch expression needs C# 8 in every target (plan 36): the advice is the syntax, so below it nothing is reported.
    [Theory]
    [InlineData("netstandard2.0", null)]
    [InlineData("netstandard2.0;net8.0", null)]
    [InlineData("net8.0", "7.3")]
    public void Ignores_a_project_below_csharp_8(string tfms, string? langVersion)
    {
        Assert.Empty(Run(ReturnSwitch, tfms, langVersion));
    }

    [Theory]
    [InlineData("netstandard2.0", "8.0")]
    [InlineData("netcoreapp3.1", null)]
    [InlineData("", null)]
    public void Reports_a_project_at_csharp_8_or_later(string tfms, string? langVersion)
    {
        Assert.Single(Run(ReturnSwitch, tfms, langVersion));
    }

    [Fact]
    public void Reports_return_switch()
    {
        const string source = """
            class C
            {
                int M(int x)
                {
                    switch (x)
                    {
                        case 1:
                            return 10;
                        case 2:
                            return 20;
                        default:
                            return 0;
                    }
                }
            }
            """;

        var finding = Assert.Single(Run(source));
        Assert.Equal(MatchFixtures.Id, finding.Check);
        Assert.Null(finding.Replacement);
    }

    [Fact]
    public void Reports_assignment_switch()
    {
        const string source = """
            class C
            {
                void M(int x)
                {
                    int y;
                    switch (x)
                    {
                        case 1:
                            y = 10;
                            break;
                        default:
                            y = 0;
                            break;
                    }
                }
            }
            """;

        Assert.Single(Run(source));
    }

    [Fact]
    public void Ignores_multi_statement_arms()
    {
        const string source = """
            class C
            {
                int M(int x)
                {
                    switch (x)
                    {
                        case 1:
                            Console.WriteLine(x);
                            return 10;
                        default:
                            return 0;
                    }
                }
            }
            """;

        Assert.Empty(Run(source));
    }

    [Fact]
    public void Ignores_goto_case()
    {
        const string source = """
            class C
            {
                int M(int x)
                {
                    switch (x)
                    {
                        case 1:
                            goto case 2;
                        case 2:
                            return 0;
                    }
                }
            }
            """;

        Assert.Empty(Run(source));
    }

    [Fact]
    public void Ignores_switch_with_too_few_sections()
    {
        const string source = """
            class C
            {
                int M(int x)
                {
                    switch (x)
                    {
                        case 1:
                            return 10;
                    }

                    return 0;
                }
            }
            """;

        Assert.Empty(Run(source));
    }

    [Fact]
    public void Reports_throwing_arm_mixed_with_a_return_arm()
    {
        const string source = """
            class C
            {
                int M(int x)
                {
                    switch (x)
                    {
                        case 1:
                            return 10;
                        default:
                            throw new System.Exception();
                    }
                }
            }
            """;

        Assert.Single(Run(source));
    }

    [Fact]
    public void Ignores_arms_with_mismatched_kinds()
    {
        const string source = """
            class C
            {
                int y;

                int M(int x)
                {
                    switch (x)
                    {
                        case 1:
                            return 10;
                        default:
                            y = 0;
                            break;
                    }

                    return 0;
                }
            }
            """;

        Assert.Empty(Run(source));
    }

    [Fact]
    public void Ignores_assignment_arms_with_different_targets()
    {
        const string source = """
            class C
            {
                int a;
                int b;

                void M(int x)
                {
                    switch (x)
                    {
                        case 1:
                            a = 1;
                            break;
                        default:
                            b = 2;
                            break;
                    }
                }
            }
            """;

        Assert.Empty(Run(source));
    }

    [Fact]
    public void Ignores_arm_that_is_not_return_throw_or_assignment()
    {
        const string source = """
            class C
            {
                void M(int x)
                {
                    switch (x)
                    {
                        case 1:
                            Foo();
                            break;
                        default:
                            Foo();
                            break;
                    }
                }
            }
            """;

        Assert.Empty(Run(source));
    }

    [Fact]
    public void Reports_switch_with_a_braced_single_statement_arm()
    {
        const string source = """
            class C
            {
                int M(int x)
                {
                    switch (x)
                    {
                        case 1:
                            {
                                return 10;
                            }
                        default:
                            return 0;
                    }
                }
            }
            """;

        Assert.Single(Run(source));
    }

    [Fact]
    public void Ignores_switch_expression()
    {
        const string source = """
            class C
            {
                int M(int x) => x switch
                {
                    1 => 10,
                    _ => 0
                };
            }
            """;

        Assert.Empty(Run(source));
    }
}
