using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class DelegateBeginInvokePatternTests
{
    [Theory]
    [InlineData("work.BeginInvoke(null, null);", "work.BeginInvoke")]
    [InlineData("var r = work.BeginInvoke(null, null); work.EndInvoke(r);", "work.BeginInvoke")]
    [InlineData("step.BeginInvoke(1, null, null);", "step.BeginInvoke")]
    public void Apply_reports_delegate_begin_invoke(string statement, string reported)
    {
        var (source, findings) = Run(statement);

        Assert.Equal(MatchFixtures.ColumnOfLast(source, reported), Assert.Single(findings).Column);
    }

    [Theory]
    [InlineData("control.BeginInvoke(work);")]
    [InlineData("text.BeginInvoke();")]
    [InlineData("Task.Run(work);")]
    public void Apply_skips_class_methods_extensions_and_tasks(string statement)
    {
        Assert.Empty(Run(statement).Findings);
    }

    [Theory]
    [InlineData(new[] { "netstandard2.0" }, 1)]
    [InlineData(new[] { "net48", "net8.0" }, 1)]
    [InlineData(new[] { "net48" }, 0)]
    [InlineData(new[] { "net472", "net48" }, 0)]
    public void Apply_skips_projects_that_target_only_dotnet_framework(string[] targets, int expected)
    {
        Assert.Equal(expected, Run("work.BeginInvoke(null, null);", targets).Findings.Count);
    }

    private static (string Source, IReadOnlyList<Finding> Findings) Run(string statement, IReadOnlyList<string>? targets = null)
    {
        var source = $$"""
            using System;
            using System.Threading.Tasks;

            public delegate void Step(int n);

            public class Control { public IAsyncResult? BeginInvoke(Delegate method) => null; }

            public static class TextExtensions { public static void BeginInvoke(this string text) { } }

            public class Worker
            {
                void Run(Func<int> work, Step step, Control control, string text)
                {
                    {{statement}}
                }
            }
            """;
        var ctx = MatchFixtures.Context(source, targetFrameworks: targets);
        DelegateBeginInvokePattern.Apply(ctx, MatchFixtures.Id);
        return (source, ctx.Findings);
    }
}
