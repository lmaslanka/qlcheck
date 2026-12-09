using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class ConfigureAwaitFalsePatternTests
{
    [Theory]
    [InlineData("await File.ReadAllTextAsync(path);", "await File.ReadAllTextAsync(path)", "await File.ReadAllTextAsync(path).ConfigureAwait(false)")]
    [InlineData("var n = await vt;", "await vt", "await vt.ConfigureAwait(false)")]
    [InlineData("await (Task)boxed;", "await (Task)boxed", "await ((Task)boxed).ConfigureAwait(false)")]
    [InlineData("await Task.Delay(1);", "await Task.Delay(1)", "await Task.Delay(1).ConfigureAwait(false)")]
    public void Apply_reports_an_unconfigured_await_in_library_code(string statement, string reported, string replacement)
    {
        var (source, findings) = Run(statement);

        var finding = Assert.Single(findings);
        Assert.Equal(MatchFixtures.ColumnOfLast(source, reported), finding.Column);
        Assert.Equal(replacement, finding.Replacement);
    }

    [Theory]
    [InlineData("await Task.Delay(1).ConfigureAwait(false);")]
    [InlineData("await Task.Delay(1).ConfigureAwait(true);")]
    [InlineData("await Task.Yield();")]
    [InlineData("await Task.CompletedTask;")]
    [InlineData("var n = await Task.FromResult(1);")]
    [InlineData("var n = await ValueTask.FromResult(1);")]
    [InlineData("await foreach (var item in Items()) { }")]
    public void Apply_skips_configured_awaits_other_awaitables_and_completed_wraps(string statement)
    {
        Assert.Empty(Run(statement).Findings);
    }

    [Theory]
    [InlineData("class Program { static void Main() { } }")]
    [InlineData("System.Console.WriteLine();")]
    public void Apply_skips_app_compilations(string other)
    {
        Assert.Empty(Run("await Task.Delay(1);", otherFile: other).Findings);
    }

    [Fact]
    public void Apply_skips_test_files()
    {
        Assert.Empty(Run("await Task.Delay(1);", path: "tests/LoaderTests.cs").Findings);
    }

    private static (string Source, IReadOnlyList<Finding> Findings) Run(string statement, string path = "Repo.cs", string? otherFile = null)
    {
        var source = $$"""
            using System.Collections.Generic;
            using System.IO;
            using System.Threading.Tasks;

            public class Loader
            {
                public async Task Load(string path, ValueTask<int> vt, object boxed)
                {
                    {{statement}}
                }

                static async IAsyncEnumerable<int> Items() { await Task.Yield(); yield return 1; }
            }
            """;
        var ctx = MatchFixtures.Context(source, path: path, otherFiles: otherFile is null ? null : [otherFile]);
        ConfigureAwaitFalsePattern.Apply(ctx, MatchFixtures.Id);
        return (source, ctx.Findings);
    }
}
