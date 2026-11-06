using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class AzureFunctionPatternTests
{
    [Theory]
    [InlineData("[Function(\"Run\")] public void Run() { Work(); }")]
    [InlineData("[FunctionName(\"Run\")] public void Run() { Work(); }")]
    [InlineData("[Function(\"Run\")] public void Run() => Work();")]
    [InlineData("[Function(\"Run\")] public void Run() { try { Work(); } finally { Work(); } }")]
    [InlineData("[Function(\"Run\")] public void Run() { if (true) { try { Work(); } catch (Exception) { } } }")]
    public void ErrorHandling_reports_an_entry_point_without_a_top_level_catch(string member)
    {
        Assert.Single(Run(member));
    }

    [Theory]
    [InlineData("[Function(\"Run\")] public void Run() { try { Work(); } catch (Exception) { Work(); } }")]
    [InlineData("[FunctionName(\"Run\")] public void Run() { var a = 1; try { Work(); } catch (InvalidOperationException) { Work(); } }")]
    [InlineData("public void Run() { Work(); }")]
    [InlineData("[Obsolete] public void Run() { Work(); }")]
    public void ErrorHandling_skips_handled_entry_points_and_other_methods(string member)
    {
        Assert.Empty(Run(member));
    }

    private static IReadOnlyList<Finding> Run(string member)
    {
        var ctx = MatchFixtures.Context($$"""
            using System;

            class FunctionAttribute(string name) : Attribute;

            class FunctionNameAttribute(string name) : Attribute;

            class C
            {
                {{member}}

                void Work()
                {
                }
            }
            """);
        AzureFunctionPattern.ErrorHandling(ctx, MatchFixtures.Id);
        return ctx.Findings;
    }
}
