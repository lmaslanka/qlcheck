using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class PreferAwaitablePatternTests
{
    [Theory]
    [InlineData("async Task M(Task<string> t) { var s = t.Result; await Task.Yield(); }", "t.Result", "await t")]
    [InlineData("async Task<int> M(Task<string> t) { await Task.Yield(); return t.Result.Length; }", "t.Result", "(await t)")]
    [InlineData("async Task<string> M(Task<string> t) { await Task.Yield(); return t.Result; }", "t.Result", "await t")]
    [InlineData("async Task M(Task<string> t) { Use(t.Result); await Task.Yield(); }", "t.Result", "await t")]
    [InlineData("async Task M(Task t) { t.Wait(); await Task.Yield(); }", "t.Wait()", "await t")]
    [InlineData("void M(Task t) { Func<Task> f = async () => { t.Wait(); await Task.Yield(); }; }", "t.Wait()", "await t")]
    [InlineData("void M(Task t) { async Task Local() { t.Wait(); await Task.Yield(); } }", "t.Wait()", "await t")]
    [InlineData("async Task M(Task<string> t, Task<string> u) { await t; var s = u.Result; }", "u.Result", "await u")]
    [InlineData("async Task M(Task<string> t) { await t; t = Task.FromResult(\"\"); var s = t.Result; }", "t.Result;", "await t")]
    public void Apply_reports_a_blocking_wait_in_an_async_function(string member, string reported, string replacement)
    {
        var (source, findings) = Run(member);

        var finding = Assert.Single(findings);
        Assert.Equal(MatchFixtures.ColumnOfLast(source, reported), finding.Column);
        Assert.Equal(replacement, finding.Replacement);
    }

    [Theory]
    [InlineData("async Task M(Task t) { var ok = t.Wait(100); await Task.Yield(); }", "t.Wait(100)")]
    [InlineData("async Task M(Task t) { t.Wait(Timeout.Infinite); await Task.Yield(); }", "t.Wait(Timeout.Infinite)")]
    [InlineData("async Task M(Task<string> t) { lock (_gate) { var s = t.Result; } await Task.Yield(); }", "t.Result")]
    public void Apply_reports_without_a_replacement_where_await_does_not_fit(string member, string reported)
    {
        var (source, findings) = Run(member);

        var finding = Assert.Single(findings);
        Assert.Equal(MatchFixtures.ColumnOfLast(source, reported), finding.Column);
        Assert.Null(finding.Replacement);
    }

    [Theory]
    [InlineData("void M(Task<string> t) { var s = t.Result; t.Wait(); }")]
    [InlineData("async Task M(Task<string> t) { Func<string> f = () => t.Result; await Task.Yield(); }")]
    [InlineData("async Task M(Task<string> t) { var s = t.GetAwaiter().GetResult(); await Task.Yield(); }")]
    [InlineData("async Task M(Task<string> t) { await t; var s = t.Result; }")]
    [InlineData("async Task M(Task<string> t) { await t.ConfigureAwait(false); var s = t.Result; }")]
    [InlineData("async Task M(Task<string> t, Task<string> u) { await Task.WhenAll(t, u); var s = t.Result + u.Result; }")]
    [InlineData("async Task M(Task<string> t, Task<string> u) { await Task.WhenAny(t, u); var s = t.Result; }")]
    [InlineData("async Task M(Outcome o) { var s = o.Result; await Task.Yield(); }")]
    public void Apply_skips_sync_functions_awaited_tasks_and_other_types(string member)
    {
        Assert.Empty(Run(member).Findings);
    }

    private static (string Source, IReadOnlyList<Finding> Findings) Run(string member)
    {
        var source = $$"""
            using System;
            using System.Threading;
            using System.Threading.Tasks;

            class Outcome { public string Result { get; } = ""; }

            class Worker
            {
                private readonly object _gate = new();

                {{member}}

                static void Use(string s) { }
            }
            """;
        var ctx = MatchFixtures.Context(source);
        PreferAwaitablePattern.Apply(ctx, MatchFixtures.Id);
        return (source, ctx.Findings);
    }
}
