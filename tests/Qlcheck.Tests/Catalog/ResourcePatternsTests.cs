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

    private const string QueryableIncludeExtension =
        """
        using System.Linq;
        static class Ext { public static IQueryable<T> Include<T>(this IQueryable<T> source, string path) => source; }
        """;

    [Fact]
    public void CartesianExplosion_reports_two_includes_on_a_queryable()
    {
        var ctx = MatchFixtures.Context(
            QueryableIncludeExtension + "\nclass C { void M(IQueryable<int> query) { var q = query.Include(\"A\").Include(\"B\"); } }");
        ResourcePatterns.CartesianExplosion(ctx, MatchFixtures.Id);
        Assert.NotEmpty(ctx.Findings);
    }

    [Fact]
    public void CartesianExplosion_ignores_a_single_include()
    {
        var ctx = MatchFixtures.Context(
            QueryableIncludeExtension + "\nclass C { void M(IQueryable<int> query) { var q = query.Include(\"A\"); } }");
        ResourcePatterns.CartesianExplosion(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void CartesianExplosion_ignores_include_on_a_non_queryable_type()
    {
        var ctx = MatchFixtures.Context(
            """
            class Builder { public Builder Include(string path) => this; }
            class C { void M(Builder b) { b.Include("A").Include("B"); } }
            """);
        ResourcePatterns.CartesianExplosion(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void DiscardedInclude_reports_an_include_used_as_a_statement()
    {
        var ctx = MatchFixtures.Context(
            QueryableIncludeExtension + "\nclass C { void M(IQueryable<int> query) { query.Include(\"A\"); } }");
        ResourcePatterns.DiscardedInclude(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void DiscardedInclude_ignores_a_reassigned_include()
    {
        var ctx = MatchFixtures.Context(
            QueryableIncludeExtension + "\nclass C { void M(IQueryable<int> query) { query = query.Include(\"A\"); } }");
        ResourcePatterns.DiscardedInclude(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void RedundantInclude_reports_a_duplicate_include_in_the_same_chain()
    {
        var ctx = MatchFixtures.Context(
            QueryableIncludeExtension + "\nclass C { void M(IQueryable<int> query) { var q = query.Include(\"A\").Include(\"A\"); } }");
        ResourcePatterns.RedundantInclude(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void RedundantInclude_ignores_distinct_includes()
    {
        var ctx = MatchFixtures.Context(
            QueryableIncludeExtension + "\nclass C { void M(IQueryable<int> query) { var q = query.Include(\"A\").Include(\"B\"); } }");
        ResourcePatterns.RedundantInclude(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void LockReadonlyField_reports_locking_on_a_mutable_field()
    {
        var ctx = MatchFixtures.Context(
            "class C { object _lock = new object(); void M() { System.Threading.Monitor.Enter(_lock); } }");
        ResourcePatterns.LockReadonlyField(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void LockReadonlyField_ignores_locking_on_a_readonly_field()
    {
        var ctx = MatchFixtures.Context(
            "class C { readonly object _lock = new object(); void M() { System.Threading.Monitor.Enter(_lock); } }");
        ResourcePatterns.LockReadonlyField(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void WeakLock_reports_locking_on_this()
    {
        var ctx = MatchFixtures.Context("class C { void M() { System.Threading.Monitor.Enter(this); } }");
        ResourcePatterns.WeakLock(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void WeakLock_ignores_locking_on_a_dedicated_field()
    {
        var ctx = MatchFixtures.Context(
            "class C { readonly object _lock = new object(); void M() { System.Threading.Monitor.Enter(_lock); } }");
        ResourcePatterns.WeakLock(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void WeakLockObject_reports_locking_on_a_string()
    {
        var ctx = MatchFixtures.Context("class C { void M(string key) { System.Threading.Monitor.Enter(key); } }");
        ResourcePatterns.WeakLockObject(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void WeakLockObject_ignores_locking_on_a_dedicated_field()
    {
        var ctx = MatchFixtures.Context(
            "class C { readonly object _lock = new object(); void M() { System.Threading.Monitor.Enter(_lock); } }");
        ResourcePatterns.WeakLockObject(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void DisposeImplementsInterface_reports_a_dispose_method_on_a_non_disposable_class()
    {
        var ctx = MatchFixtures.Context("class C { public void Dispose() { } }");
        ResourcePatterns.DisposeImplementsInterface(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void DisposeImplementsInterface_ignores_a_dispose_method_implementing_idisposable()
    {
        var ctx = MatchFixtures.Context(
            "class C : System.IDisposable { public void Dispose() { System.GC.SuppressFinalize(this); } }");
        ResourcePatterns.DisposeImplementsInterface(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void DisposableFinalizer_reports_a_disposable_class_with_an_unmanaged_handle_and_no_finalizer()
    {
        var ctx = MatchFixtures.Context(
            "class C : System.IDisposable { System.IntPtr handle; public void Dispose() { System.GC.SuppressFinalize(this); } }");
        ResourcePatterns.DisposableFinalizer(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void DisposableFinalizer_ignores_a_disposable_class_with_an_unmanaged_handle_and_a_finalizer()
    {
        var ctx = MatchFixtures.Context(
            "class C : System.IDisposable { System.IntPtr handle; ~C() { } public void Dispose() { System.GC.SuppressFinalize(this); } }");
        ResourcePatterns.DisposableFinalizer(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void DisposableFinalizer_ignores_a_managed_only_disposable_class_with_no_finalizer()
    {
        var ctx = MatchFixtures.Context(
            "class C : System.IDisposable { System.IO.MemoryStream stream = new System.IO.MemoryStream(); public void Dispose() { stream.Dispose(); System.GC.SuppressFinalize(this); } }");
        ResourcePatterns.DisposableFinalizer(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void DisposableMembers_reports_a_disposable_field_without_idisposable()
    {
        var ctx = MatchFixtures.Context("class C { System.IO.MemoryStream stream = new System.IO.MemoryStream(); }");
        ResourcePatterns.DisposableMembers(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void DisposableMembers_ignores_a_class_that_already_implements_idisposable()
    {
        var ctx = MatchFixtures.Context(
            """
            class C : System.IDisposable
            {
                System.IO.MemoryStream stream = new System.IO.MemoryStream();
                public void Dispose() { stream.Dispose(); System.GC.SuppressFinalize(this); }
            }
            """);
        ResourcePatterns.DisposableMembers(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void DisposeOwnMembers_reports_a_dispose_method_that_skips_a_disposable_field()
    {
        var ctx = MatchFixtures.Context(
            """
            class C : System.IDisposable
            {
                System.IO.MemoryStream stream = new System.IO.MemoryStream();
                public void Dispose() { System.GC.SuppressFinalize(this); }
            }
            """);
        ResourcePatterns.DisposeOwnMembers(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void DisposeOwnMembers_ignores_a_dispose_method_that_disposes_its_field()
    {
        var ctx = MatchFixtures.Context(
            """
            class C : System.IDisposable
            {
                System.IO.MemoryStream stream = new System.IO.MemoryStream();
                public void Dispose() { stream.Dispose(); System.GC.SuppressFinalize(this); }
            }
            """);
        ResourcePatterns.DisposeOwnMembers(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void DisposeOwnMembers_ignores_a_null_conditional_dispose_call()
    {
        var ctx = MatchFixtures.Context(
            """
            class C : System.IDisposable
            {
                System.IO.MemoryStream stream = new System.IO.MemoryStream();
                public void Dispose() { stream?.Dispose(); System.GC.SuppressFinalize(this); }
            }
            """);
        ResourcePatterns.DisposeOwnMembers(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void NoDoubleDispose_reports_a_second_dispose_call_on_the_same_variable()
    {
        var ctx = MatchFixtures.Context(
            "class C { void M() { var s = new System.IO.MemoryStream(); s.Dispose(); s.Dispose(); } }");
        ResourcePatterns.NoDoubleDispose(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void NoDoubleDispose_ignores_a_single_dispose_call()
    {
        var ctx = MatchFixtures.Context(
            "class C { void M() { var s = new System.IO.MemoryStream(); s.Dispose(); } }");
        ResourcePatterns.NoDoubleDispose(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void NoDoubleDispose_ignores_dispose_calls_in_mutually_exclusive_branches()
    {
        var ctx = MatchFixtures.Context(
            """
            class C
            {
                void M(System.IDisposable r, bool c)
                {
                    if (c) { r.Dispose(); } else { r.Dispose(); }
                }
            }
            """);
        ResourcePatterns.NoDoubleDispose(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }
}
