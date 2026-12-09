using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class PreferCancellationTokenPatternTests
{
    [Theory]
    [InlineData("async Task M(string path, CancellationToken ct) { await File.ReadAllTextAsync(path); }", "File.ReadAllTextAsync(path)", "File.ReadAllTextAsync(path, cancellationToken: ct)")]
    [InlineData("async Task M(CancellationToken ct) { await Task.Delay(1); }", "Task.Delay(1)", "Task.Delay(1, cancellationToken: ct)")]
    [InlineData("async Task M(IQueryable<int> query, CancellationToken ct) { await query.ToListAsync(); }", "query.ToListAsync()", "query.ToListAsync(cancellationToken: ct)")]
    [InlineData("void M(CancellationToken ct) { Func<Task> f = () => Task.Delay(1); }", "Task.Delay(1)", "Task.Delay(1, cancellationToken: ct)")]
    [InlineData("async Task M(CancellationToken ct) { await new Repo().SaveAsync(1); }", "new Repo().SaveAsync(1)", "new Repo().SaveAsync(1, token: ct)")]
    public void Apply_reports_a_call_that_leaves_out_the_token_in_scope(string member, string reported, string replacement)
    {
        var (source, findings) = Run(member);

        var finding = Assert.Single(findings);
        Assert.Equal(MatchFixtures.ColumnOfLast(source, reported), finding.Column);
        Assert.Equal(replacement, finding.Replacement);
        Assert.Contains("`ct`", finding.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("async Task M() { await Task.Delay(1); }")]
    [InlineData("async Task M(CancellationToken ct) { await Task.Delay(1, CancellationToken.None); }")]
    [InlineData("async Task M(CancellationToken ct) { await Task.Delay(1, default); }")]
    [InlineData("async Task M(CancellationToken ct, CancellationToken other) { await Task.Delay(1, other); }")]
    [InlineData("void M(CancellationToken ct) { Use(\"x\"); }")]
    [InlineData("async Task M(CancellationToken a, CancellationToken b) { await Task.Delay(1); }")]
    [InlineData("async Task M() { var ct = CancellationToken.None; await Task.Delay(1); }")]
    [InlineData("void M(CancellationToken ct) { Expression<Func<int, Task>> e = x => Task.Delay(x); }")]
    [InlineData("async Task M(CancellationToken ct) { await new Repo().LoadAsync(1); }")]
    [InlineData("async Task M(CancellationToken ct) { await Repo.RunAsync(1, 2); }")]
    public void Apply_skips_passed_tokens_missing_overloads_and_ambiguous_scopes(string member)
    {
        Assert.Empty(Run(member).Findings);
    }

    private static (string Source, IReadOnlyList<Finding> Findings) Run(string member)
    {
        var source = $$"""
            using System;
            using System.Collections.Generic;
            using System.IO;
            using System.Linq;
            using System.Linq.Expressions;
            using System.Threading;
            using System.Threading.Tasks;

            static class QueryExtensions
            {
                public static Task<List<T>> ToListAsync<T>(this IQueryable<T> query, CancellationToken cancellationToken = default) => Task.FromResult(new List<T>());
            }

            class Repo
            {
                public Task SaveAsync(int id) => Task.CompletedTask;
                public Task SaveAsync(int id, CancellationToken token) => Task.CompletedTask;
                public Task LoadAsync(int id) => Task.CompletedTask;
                private Task LoadAsync(int id, CancellationToken token) => Task.CompletedTask;
                public static Task RunAsync(params int[] ids) => Task.CompletedTask;
                public static Task RunAsync(int[] ids, CancellationToken token) => Task.CompletedTask;
            }

            class Worker
            {
                {{member}}

                static void Use(string s) { }
            }
            """;
        var ctx = MatchFixtures.Context(source);
        PreferCancellationTokenPattern.Apply(ctx, MatchFixtures.Id);
        return (source, ctx.Findings);
    }
}
