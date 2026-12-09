using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class PreferAsyncOverloadPatternTests
{
    [Theory]
    [InlineData("async Task<int> LengthAsync(string path) { var text = File.ReadAllText(path); return text.Length; }", "File.ReadAllText(path)", "ReadAllTextAsync", "await File.ReadAllTextAsync(path)")]
    [InlineData("async Task M(FileStream stream) { stream.Flush(); await Task.Yield(); }", "stream.Flush()", "FlushAsync", "await stream.FlushAsync()")]
    [InlineData("async Task M(Shop db, CancellationToken ct) { db.SaveChanges(); await Task.Yield(); }", "db.SaveChanges()", "SaveChangesAsync", "await db.SaveChangesAsync(cancellationToken: ct)")]
    [InlineData("async Task M(Shop db) { db.SaveChanges(); await Task.Yield(); }", "db.SaveChanges()", "SaveChangesAsync", "await db.SaveChangesAsync()")]
    [InlineData("async Task M(Process process) { process.WaitForExit(); await Task.Yield(); }", "process.WaitForExit()", "WaitForExitAsync", "await process.WaitForExitAsync()")]
    [InlineData("async Task M(SemaphoreSlim semaphore) { semaphore.Wait(); await Task.Yield(); }", "semaphore.Wait()", "WaitAsync", "await semaphore.WaitAsync()")]
    [InlineData("async Task M(Derived job) { job.Run(); await Task.Yield(); }", "job.Run()", "RunAsync", "await job.RunAsync()")]
    [InlineData("async Task<int> M(Bag bag) { return bag.Total(); }", "bag.Total()", "TotalAsync", "await bag.TotalAsync()")]
    [InlineData("async Task<string> M(StreamReader reader) { var line = reader.ReadLine().Trim(); await Task.Yield(); return line; }", "reader.ReadLine()", "ReadLineAsync", "(await reader.ReadLineAsync())")]
    [InlineData("async Task<string?> M(StreamReader reader, CancellationToken ct) => reader.ReadLine();", "reader.ReadLine()", "ReadLineAsync", "await reader.ReadLineAsync(cancellationToken: ct)")]
    [InlineData("void M() { Func<Task> f = async () => { File.ReadAllText(\"a\"); await Task.Yield(); }; }", "File.ReadAllText(\"a\")", "ReadAllTextAsync", "await File.ReadAllTextAsync(\"a\")")]
    [InlineData("void M() { async Task Local() { File.ReadAllText(\"a\"); await Task.Yield(); } }", "File.ReadAllText(\"a\")", "ReadAllTextAsync", "await File.ReadAllTextAsync(\"a\")")]
    public void A_sync_call_with_an_awaitable_twin_in_an_async_function_is_reported(string member, string reported, string twin, string replacement)
    {
        var (source, findings) = Run(member);

        var finding = Assert.Single(findings);
        Assert.Equal($"{MatchFixtures.Message} `{twin}` takes the same arguments.", finding.Message);
        Assert.Equal(MatchFixtures.ColumnOfLast(source, reported), finding.Column);
        Assert.Equal(replacement, finding.Replacement);
    }

    [Fact]
    public void A_conditional_call_is_reported_without_a_replacement()
    {
        var (_, findings) = Run("async Task<string?> M(StreamReader? reader) { await Task.Yield(); return reader?.ReadLine(); }");

        Assert.Null(Assert.Single(findings).Replacement);
    }

    [Theory]
    [InlineData("int M(string path) => File.ReadAllText(path).Length;")]
    [InlineData("async Task<int> M(string[] paths) { await Task.Yield(); return paths.Select(path => File.ReadAllText(path)).Count(); }")]
    [InlineData("async Task M(string path) { lock (_gate) { File.ReadAllText(path); } await Task.Yield(); }")]
    [InlineData("async Task M() { Thread.Sleep(10); await Task.Yield(); }")]
    [InlineData("async Task<string> M(object value) { await Task.Yield(); return JsonSerializer.Serialize(value); }")]
    [InlineData("async Task<int> M(Svc svc) { await Task.Yield(); return svc.Other(); }")]
    [InlineData("async Task<int> M(Svc svc) { await Task.Yield(); return svc.Old(); }")]
    [InlineData("async Task<int> M(Svc svc) { await Task.Yield(); return svc.Hidden(); }")]
    [InlineData("async Task<int> M(Svc svc) { await Task.Yield(); return svc.Mismatch(1); }")]
    [InlineData("async Task M(byte[] buffer) { new MemoryStream().Write(buffer, 0, 1); await Task.Yield(); }")]
    [InlineData("async Task M(StringWriter writer) { writer.WriteLine(\"x\"); await Task.Yield(); }")]
    [InlineData("async Task M(StringReader reader) { reader.ReadLine(); await Task.Yield(); }")]
    [InlineData("async Task M() { Console.Out.WriteLine(\"x\"); Console.Error.Flush(); Console.In.ReadLine(); await Task.Yield(); }")]
    [InlineData("async Task M(XmlReader reader, XmlWriter writer) { reader.Read(); writer.Flush(); await Task.Yield(); }")]
    [InlineData("async Task M(Shop db, Microsoft.EntityFrameworkCore.DbSet<string> set) { db.Add(\"x\"); set.Add(\"y\"); set.AddRange(\"z\"); await Task.Yield(); }")]
    [InlineData("async Task M(Task task) { task.Wait(); await Task.Yield(); }")]
    [InlineData("async Task M(Task task, CancellationToken ct) { task.Wait(); await Task.Yield(); }")]
    [InlineData("async Task<int> M(IQueryable<int> query) { await Task.Yield(); return query.ToList().Count; }")]
    [InlineData("async Task<string> M(string path) => await File.ReadAllTextAsync(path);")]
    public void Calls_without_a_usable_twin_or_out_of_scope_are_not_reported(string member)
    {
        Assert.Empty(Run(member).Findings);
    }

    [Theory]
    [InlineData("class Src { public int Read() => 1; public async Task<int> ReadAsync() { await Task.Yield(); return Read(); } }")]
    [InlineData("class Src : Stream { public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) { await Task.Yield(); return Read(buffer, offset, count); } public override bool CanRead => true; public override bool CanSeek => false; public override bool CanWrite => false; public override long Length => 0; public override long Position { get; set; } public override void Flush() { } public override int Read(byte[] buffer, int offset, int count) => 0; public override long Seek(long offset, SeekOrigin origin) => 0; public override void SetLength(long value) { } public override void Write(byte[] buffer, int offset, int count) { } }")]
    [InlineData("interface ISrc { Task<int> ReadAsync(); } class Src : ISrc { public int Read() => 1; public async Task<int> ReadAsync() { await Task.Yield(); return Read(); } }")]
    public void The_sync_fallback_inside_the_twin_itself_is_not_reported(string type)
    {
        Assert.Empty(Run(string.Empty, type).Findings);
    }

    [Theory]
    [InlineData("net48")]
    [InlineData("netstandard2.0")]
    [InlineData("net8.0;net48")]
    public void A_twin_some_target_lacks_is_not_suggested(string tfms)
    {
        Assert.Empty(Run("async Task<int> LengthAsync(string path) { var text = File.ReadAllText(path); await Task.Yield(); return text.Length; }", tfms: tfms).Findings);
    }

    [Theory]
    [InlineData("net5.0", "ReadAllTextAsync WaitForExitAsync")]
    [InlineData("netstandard2.1", "ReadAllTextAsync")]
    [InlineData("netcoreapp3.1", "ReadAllTextAsync")]
    public void Each_twin_is_gated_by_the_framework_that_added_it(string tfms, string twins)
    {
        var (_, findings) = Run("async Task M(Process process, string path) { process.WaitForExit(); File.ReadAllText(path); await Task.Yield(); }", tfms: tfms);

        Assert.Equal(twins.Split(' '), findings.Select(finding => finding.Message.Split('`')[1]).Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("net6.0", 0)]
    [InlineData("net8.0", 1)]
    public void CancelAsync_is_suggested_only_where_every_target_has_it(string tfms, int count)
    {
        Assert.Equal(count, Run("async Task M(CancellationTokenSource source) { source.Cancel(); await Task.Yield(); }", tfms: tfms).Findings.Count);
    }

    [Theory]
    [InlineData("net6.0", "await reader.ReadLineAsync()")]
    [InlineData("net8.0", "await reader.ReadLineAsync(cancellationToken: ct)")]
    public void The_token_overload_is_suggested_only_where_every_target_has_it(string tfms, string replacement)
    {
        var (_, findings) = Run("async Task<string?> M(StreamReader reader, CancellationToken ct) => reader.ReadLine();", tfms: tfms);

        Assert.Equal(replacement, Assert.Single(findings).Replacement);
    }

    // Twins plan 39's table missed (plan 40): each is newer than netstandard2.0, and the index says so.
    [Theory]
    [InlineData("async Task M(TcpClient tcp, IPEndPoint endPoint) { tcp.Connect(endPoint); await Task.Yield(); }")]
    [InlineData("async Task M(DbConnection connection) { connection.GetSchema(); await Task.Yield(); }")]
    public void A_twin_netstandard_2_0_lacks_is_not_suggested_there(string member)
    {
        Assert.Empty(Run(member, tfms: "netstandard2.0").Findings);
    }

    [Theory]
    [InlineData("async Task M(TcpClient tcp, string host, int port, CancellationToken ct) { tcp.Connect(host, port); await Task.Yield(); }", "await tcp.ConnectAsync(host, port)")]
    [InlineData("async Task M(TcpListener listener, CancellationToken ct) { listener.AcceptTcpClient(); await Task.Yield(); }", "await listener.AcceptTcpClientAsync()")]
    public void The_token_twin_netstandard_2_0_lacks_falls_back_to_the_twin_without_a_token(string member, string replacement)
    {
        Assert.Equal(replacement, Assert.Single(Run(member, tfms: "netstandard2.0").Findings).Replacement);
    }

    [Theory]
    [InlineData("netcoreapp3.1", 0)]
    [InlineData("net5.0", 1)]
    public void GetSchemaAsync_is_suggested_from_net_5(string tfms, int count)
    {
        Assert.Equal(count, Run("async Task M(DbConnection connection) { connection.GetSchema(); await Task.Yield(); }", tfms: tfms).Findings.Count);
    }

    private static (string Source, IReadOnlyList<Finding> Findings) Run(string member, string types = "", string? tfms = null)
    {
        var source = $$"""
            #nullable enable
            using System;
            using System.Data.Common;
            using System.Diagnostics;
            using System.IO;
            using System.Linq;
            using System.Net;
            using System.Net.Sockets;
            using System.Text.Json;
            using System.Threading;
            using System.Threading.Tasks;
            using System.Xml;

            namespace Microsoft.EntityFrameworkCore
            {
                public class DbContext
                {
                    public int SaveChanges() => 0;
                    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(0);
                    public object Add(object entity) => entity;
                    public ValueTask<object> AddAsync(object entity, CancellationToken cancellationToken = default) => default;
                }

                public class DbSet<T>
                {
                    public T Add(T entity) => entity;
                    public ValueTask<T> AddAsync(T entity, CancellationToken cancellationToken = default) => default;
                    public void AddRange(params T[] entities) { }
                    public Task AddRangeAsync(params T[] entities) => Task.CompletedTask;
                }
            }

            class Shop : Microsoft.EntityFrameworkCore.DbContext { }

            class Base { public Task RunAsync() => Task.CompletedTask; }

            class Derived : Base { public void Run() { } }

            class Bag { }

            static class BagExtensions
            {
                public static int Total(this Bag bag) => 0;
                public static Task<int> TotalAsync(this Bag bag) => Task.FromResult(0);
            }

            class Svc
            {
                public int Other() => 1;
                public Task<string> OtherAsync() => Task.FromResult("");
                public int Old() => 1;
                [Obsolete] public Task<int> OldAsync() => Task.FromResult(1);
                public int Hidden() => 1;
                private Task<int> HiddenAsync() => Task.FromResult(1);
                public int Mismatch(int a) => a;
                public Task<int> MismatchAsync(string a) => Task.FromResult(1);
            }

            {{types}}

            class C
            {
                private readonly object _gate = new();

                {{member}}
            }
            """;
        var ctx = MatchFixtures.Context(source, targetFrameworks: tfms?.Split(';'));
        PreferAsyncOverloadPattern.Apply(ctx, MatchFixtures.Id);
        return (source, ctx.Findings);
    }
}
