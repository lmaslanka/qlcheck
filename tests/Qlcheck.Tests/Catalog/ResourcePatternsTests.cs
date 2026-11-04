using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class ResourcePatternsTests
{
    [Theory]
    [InlineData("class C : System.IDisposable { public void Dispose() { } }")]
    [InlineData("class C : System.IDisposable { public void Dispose() => Close(); void Close() { } }")]
    [InlineData("class C : System.IDisposable { void System.IDisposable.Dispose() { } }")]
    [InlineData("sealed class C : System.IDisposable { public void Dispose() { } ~C() { } }")]
    [InlineData("sealed partial class C : System.IDisposable { public void Dispose() { } } partial class C { ~C() { } }")]
    public void DisposablePattern_reports_dispose_without_suppress_finalize(string source)
    {
        Assert.Single(DisposablePattern(source));
    }

    [Theory]
    [InlineData("class C : System.IDisposable { public void Dispose() { System.GC.SuppressFinalize(this); } }")]
    [InlineData("class C : System.IDisposable { public void Dispose() => System.GC.SuppressFinalize(this); }")]
    [InlineData("sealed class C : System.IDisposable { public void Dispose() { } }")]
    [InlineData("sealed partial class C : System.IDisposable { } partial class C { public void Dispose() { } }")]
    [InlineData("class C : System.IDisposable { public void Dispose() { System.GC.SuppressFinalize(this); } protected virtual void Dispose(bool disposing) { } }")]
    [InlineData("class C { public void Dispose() { } }")]
    [InlineData("class C : System.IDisposable { void System.IDisposable.Dispose() { System.GC.SuppressFinalize(this); } public void Dispose() { } }")]
    public void DisposablePattern_ignores_types_that_need_no_suppress_finalize(string source)
    {
        Assert.Empty(DisposablePattern(source));
    }

    private static List<Finding> DisposablePattern(string source)
    {
        var ctx = MatchFixtures.Context(source);
        ResourcePatterns.DisposablePattern(ctx, MatchFixtures.Id);
        return ctx.Findings;
    }
}
