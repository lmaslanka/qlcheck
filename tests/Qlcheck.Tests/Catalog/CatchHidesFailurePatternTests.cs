using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class CatchHidesFailurePatternTests
{
    private const string EntryPointStubs = """
        namespace Microsoft.Extensions.Hosting
        {
            using System.Threading;
            using System.Threading.Tasks;

            public abstract class BackgroundService
            {
                protected abstract Task ExecuteAsync(CancellationToken stoppingToken);
            }
        }

        namespace Microsoft.AspNetCore.Http
        {
            using System.Threading.Tasks;

            public class HttpContext
            {
            }

            public delegate Task RequestDelegate(HttpContext context);

            public interface IMiddleware
            {
                Task InvokeAsync(HttpContext context, RequestDelegate next);
            }
        }

        namespace Microsoft.AspNetCore.Diagnostics
        {
            using System;
            using System.Threading;
            using System.Threading.Tasks;
            using Microsoft.AspNetCore.Http;

            public interface IExceptionHandler
            {
                ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken);
            }
        }

        namespace Microsoft.Azure.Functions.Worker
        {
            using System;

            [AttributeUsage(AttributeTargets.Method)]
            public sealed class FunctionAttribute : Attribute
            {
                public FunctionAttribute(string name) => Name = name;

                public string Name { get; }
            }
        }
        """;

    [Theory]
    [InlineData("User? M(int id) { try { return Load(id); } catch { logger.LogError(\"x\"); return null; } }", "returns a default value")]
    [InlineData("List<User> M(int id) { try { return Load(id).Friends; } catch (SystemException) { return []; } }", "returns a default value")]
    [InlineData("int M(int id) { try { return Load(id).Id; } catch { return default; } }", "returns a default value")]
    [InlineData("void M(int[] ids) { foreach (var id in ids) { try { Use(users.FirstOrDefault(u => u.Id == id)); } catch { logger.LogWarning(\"skip\"); continue; } } }", "logs and carries on")]
    [InlineData("void M(int id) { try { Use(users.Single(u => u.Id == id)); } catch (SystemException ex) { logger.LogError(ex, \"x\"); } }", "logs and carries on")]
    [InlineData("void M(int id) { try { Use(users.Find(u => u.Id == id)); } catch { Serilog.Log.Warning(\"x\"); return; } }", "logs and carries on")]
    public void Apply_reports_a_catch_all_that_hides_the_failure(string member, string detail)
    {
        var (findings, source) = Run(member);
        var finding = Assert.Single(findings);
        Assert.Contains(detail, finding.Message);
        Assert.Equal(Column(source, "catch"), finding.Column);
        Assert.Null(finding.Replacement);
    }

    [Theory]
    [InlineData("User? M(int id) { try { return Load(id); } catch (Exception ex) { logger.LogError(ex, \"x\"); return null; } }")]
    [InlineData("User? M(int id) { try { return Load(id); } catch (System.Exception) { return null; } }")]
    [InlineData("User? M(int id) { try { return Load(id); } catch { logger.LogError(\"x\"); throw; } }")]
    [InlineData("User? M(int id) { try { return Load(id); } catch { } return null; }")]
    [InlineData("User? M(int id) { try { return Load(id); } catch (InvalidOperationException) { return null; } }")]
    [InlineData("User? M(int id) { try { return Load(id); } catch (SystemException ex) when (ex.Data.Count > 0) { return null; } }")]
    [InlineData("void M(string[] files) { foreach (var file in files) { try { Import(file); } catch { logger.LogWarning(\"skip\"); continue; } } }")]
    [InlineData("User? M(int id) { try { return Load(id); } catch { return Missing(id); } }")]
    [InlineData("void M(int id) { try { Use(users.First(u => u.Id == id)); } catch { Notify(id); } }")]
    public void Apply_ignores_catches_that_do_not_hide_a_failure_here(string member)
    {
        Assert.Empty(Run(member).Findings);
    }

    private const string HiddenFailure = "try { C.Use(new C().users.Single()); } catch { new C().logger.LogError(\"x\"); }";

    [Theory]
    [InlineData("class Program { static void Main(string[] args) { BODY } }")]
    [InlineData("class Worker : Microsoft.Extensions.Hosting.BackgroundService { protected override async Task ExecuteAsync(System.Threading.CancellationToken stoppingToken) { await Task.Yield(); BODY } }")]
    [InlineData("class Guard : Microsoft.AspNetCore.Http.IMiddleware { public async Task InvokeAsync(Microsoft.AspNetCore.Http.HttpContext context, Microsoft.AspNetCore.Http.RequestDelegate next) { await next(context); BODY } }")]
    [InlineData("class Conventional { public async Task InvokeAsync(Microsoft.AspNetCore.Http.HttpContext context) { await Task.Yield(); BODY } }")]
    [InlineData("class Handler : Microsoft.AspNetCore.Diagnostics.IExceptionHandler { public ValueTask<bool> TryHandleAsync(Microsoft.AspNetCore.Http.HttpContext httpContext, Exception exception, System.Threading.CancellationToken cancellationToken) { BODY return ValueTask.FromResult(true); } }")]
    [InlineData("class Sync { [Microsoft.Azure.Functions.Worker.Function(\"Sync\")] public void Run() { BODY } }")]
    public void Apply_ignores_entry_points_where_catching_everything_is_the_job(string type)
    {
        Assert.Empty(Run(string.Empty, type.Replace("BODY", HiddenFailure, StringComparison.Ordinal)).Findings);
    }

    [Fact]
    public void Apply_reports_the_same_catch_outside_an_entry_point()
    {
        Assert.Single(Run(string.Empty, $"class Job {{ public async Task InvokeAsync(string name) {{ await Task.Yield(); {HiddenFailure} }} }}").Findings);
    }

    [Fact]
    public void Apply_ignores_test_files()
    {
        Assert.Empty(Run("User? M(int id) { try { return Load(id); } catch { return null; } }", path: "UserTests.cs").Findings);
    }

    private static int Column(string source, string at)
    {
        var index = source.IndexOf(at, source.IndexOf("static void Import(", StringComparison.Ordinal), StringComparison.Ordinal);
        return index - source.LastIndexOf('\n', index);
    }

    private static (IReadOnlyList<Finding> Findings, string Source) Run(string member, string types = "", string path = "Repo.cs")
    {
        var source = $$"""
            using System;
            using System.Collections.Generic;
            using System.Linq;
            using System.Threading.Tasks;
            using Microsoft.Extensions.Logging;

            {{LoggingStubs.Source}}

            {{EntryPointStubs}}

            class User
            {
                public int Id { get; set; }

                public List<User> Friends { get; } = [];
            }

            class C
            {
                public readonly List<User> users = [];

                public readonly ILogger logger = null!;

                public static void Use(User? user)
                {
                }

                public static void Notify(int id)
                {
                }

                public static User Load(int id) => new();

                static User Missing(int id) => new();

                static void Import(string file)
                {
                }

                {{member}}
            }

            {{types}}
            """;
        var ctx = MatchFixtures.Context(source, path: path);
        CatchHidesFailurePattern.Apply(ctx, MatchFixtures.Id);
        return (ctx.Findings, source);
    }
}
