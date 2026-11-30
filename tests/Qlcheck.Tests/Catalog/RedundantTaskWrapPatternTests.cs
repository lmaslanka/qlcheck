using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class RedundantTaskWrapPatternTests
{
    private const string Prefix = "        ";

    [Theory]
    [InlineData("var x = await Task.FromResult(n + 1);", "n + 1")]
    [InlineData("var x = await ValueTask.FromResult(n);", "n")]
    [InlineData("var x = await new ValueTask<int>(n);", "n")]
    [InlineData("var x = await (Task.FromResult(n));", "n")]
    public void Apply_reports_an_awaited_result_with_the_value_as_replacement(string statement, string replacement)
    {
        var finding = Assert.Single(Run(statement));
        Assert.Equal(replacement, finding.Replacement);
        Assert.Equal(Prefix.Length + statement.IndexOf("await", StringComparison.Ordinal) + 1, finding.Column);
    }

    [Theory]
    [InlineData("await Task.CompletedTask;")]
    [InlineData("await ValueTask.CompletedTask;")]
    public void Apply_reports_an_awaited_completed_task_without_a_replacement(string statement)
    {
        var finding = Assert.Single(Run(statement));
        Assert.Null(finding.Replacement);
    }

    [Theory]
    [InlineData("await SomeAsync();")]
    [InlineData("var x = await new ValueTask<int>(Task.FromResult(n));")]
    [InlineData("await Task.Run(() => Work());")]
    [InlineData("await Task.Delay(n);")]
    [InlineData("var t = Task.FromResult(n);")]
    public void Apply_ignores_other_awaits_and_tasks_that_are_not_awaited(string statement)
    {
        Assert.Empty(Run(statement));
    }

    [Fact]
    public void Apply_ignores_a_completed_task_returned_from_a_method_that_is_not_async()
    {
        Assert.Empty(Run("_ = n;", "Task<int> Get(int n) => Task.FromResult(n);"));
    }

    [Fact]
    public void Apply_reports_task_run_in_a_controller_action()
    {
        var finding = Assert.Single(RunController("public async Task<int> Get() { await Task.Run(() => Work()); return 1; }"));
        Assert.Contains("request", finding.Message);
        Assert.Null(finding.Replacement);
    }

    [Theory]
    [InlineData("public async Task<int> Get() { await Task.Run(async () => await SomeAsync()); return 1; }")]
    [InlineData("[NonAction] public async Task<int> Get() { await Task.Run(() => Work()); return 1; }")]
    [InlineData("private async Task<int> Get() { await Task.Run(() => Work()); return 1; }")]
    [InlineData("public Task<int> Get() { Func<Task> f = async () => await Task.Run(() => Work()); return Task.FromResult(1); }")]
    public void Apply_ignores_task_run_with_an_async_lambda_or_outside_an_action(string member)
    {
        Assert.Empty(RunController(member));
    }

    private static IReadOnlyList<Finding> Run(string statement, string members = "")
    {
        var ctx = MatchFixtures.Context($$"""
            using System.Threading.Tasks;

            class C
            {
                async Task M(int n)
                {
            {{Prefix}}{{statement}}
                }

                {{members}}

                static Task SomeAsync() => Task.Delay(1);

                static void Work()
                {
                }
            }
            """);
        RedundantTaskWrapPattern.Apply(ctx, MatchFixtures.Id);
        return ctx.Findings;
    }

    private static IReadOnlyList<Finding> RunController(string member)
    {
        var ctx = MatchFixtures.Context($$"""
            using System;
            using System.Threading.Tasks;
            using Microsoft.AspNetCore.Mvc;

            namespace Microsoft.AspNetCore.Mvc
            {
                public abstract class ControllerBase
                {
                }

                public sealed class NonActionAttribute : Attribute
                {
                }
            }

            namespace Sample
            {
                public class OrdersController : ControllerBase
                {
                    {{member}}

                    static Task SomeAsync() => Task.Delay(1);

                    static void Work()
                    {
                    }
                }
            }
            """);
        RedundantTaskWrapPattern.Apply(ctx, MatchFixtures.Id);
        return ctx.Findings;
    }
}
