using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class LookupSilentFallbackPatternTests
{
    [Theory]
    [InlineData("void M(int id) { var user = users.FirstOrDefault(u => u.Id == id); if (user == null) logger.LogWarning(\"missing {Id}\", id); }", "user == null")]
    [InlineData("void M(int[] ids) { foreach (var id in ids) { var user = users.Find(u => u.Id == id); if (user is null) { logger.LogWarning(\"skip\"); continue; } Use(user); } }", "user is null")]
    [InlineData("User M(int id) { var user = users.SingleOrDefault(u => u.Id == id); if (user is null) return null!; return user; }", "user is null")]
    [InlineData("List<User> M(int id) { var user = users.FirstOrDefault(u => u.Id == id); if (user is null) return []; return user.Friends; }", "user is null")]
    [InlineData("IEnumerable<User> M(int id) { var user = users.FirstOrDefault(u => u.Id == id); if (user is null) return Enumerable.Empty<User>(); return user.Friends; }", "user is null")]
    [InlineData("string M(int id) { var user = users.FirstOrDefault(u => u.Id == id); if (user is null) return string.Empty; return user.Name; }", "user is null")]
    [InlineData("User M(int id) { var user = users.FirstOrDefault(u => u.Id == id); if (user is null) { logger.LogWarning(\"x\"); user = new User(); } return user; }", "user is null")]
    [InlineData("bool M(int id) { if (users.FirstOrDefault(u => u.Id == id) == null) { logger.LogWarning(\"x\"); } return true; }", "users.FirstOrDefault(u => u.Id == id) == null")]
    [InlineData("void M(int id) { var user = users.FirstOrDefault(u => u.Id == id); if (user != null) { Use(user); } else { Serilog.Log.Warning(\"x\"); } }", "user != null")]
    [InlineData("Task<User> M(int id) { var user = users.FirstOrDefault(u => u.Id == id); if (user is null) return Task.FromResult<User>(null!); return Task.FromResult(user); }", "user is null")]
    [InlineData("void M(int id) { var user = users.FirstOrDefault(u => u.Id == id); if (user is null) { logger.LogWarning(\"x\"); return; } Use(user); }", "user is null")]
    [InlineData("async Task M(int id) { await Task.Yield(); var user = users.FirstOrDefault(u => u.Id == id); if (user is null) { logger.LogWarning(\"x\"); return; } Use(user); }", "user is null")]
    public void Apply_reports_a_missing_lookup_result_that_is_absorbed(string member, string at)
    {
        var (findings, source) = Run(member);
        var finding = Assert.Single(findings);
        Assert.Equal(Column(source, at), finding.Column);
        Assert.Null(finding.Replacement);
    }

    [Theory]
    [InlineData("User M(int id) { var user = users.FirstOrDefault(u => u.Id == id); if (user is null) throw new InvalidOperationException($\"no user {id}\"); return user; }")]
    [InlineData("User M(int id) { var user = users.FirstOrDefault(u => u.Id == id); if (user is null) { logger.LogWarning(\"x\"); throw new InvalidOperationException(\"x\"); } return user; }")]
    [InlineData("User M(int id) { var user = users.FirstOrDefault(u => u.Id == id); if (user is null) return Missing(id); return user; }")]
    [InlineData("User? M(int id) { var user = users.FirstOrDefault(u => u.Id == id); if (user is null) return null; return user; }")]
    [InlineData("User M(int id) { var user = users.FirstOrDefault(u => u.Id == id); if (user is null) user = new User(); return user; }")]
    [InlineData("void M(int id) { var user = users.FirstOrDefault(u => u.Id == id); if (user is null) { logger.LogWarning(\"x\"); Notify(id); } }")]
    [InlineData("void M(int id) { var user = users.First(u => u.Id == id); if (user is null) logger.LogWarning(\"x\"); }")]
    [InlineData("void M(int id) { var user = users.FirstOrDefault(u => u.Id == id); if (user is null) { } }")]
    [InlineData("void M(int id) { var user = Load(id); if (user is null) logger.LogWarning(\"x\"); }")]
    [InlineData("void M(int id) { var user = users.FirstOrDefault(u => u.Id == id); if (user != null) logger.LogWarning(\"x\"); }")]
    [InlineData("void M(int id) { var user = users.FirstOrDefault(u => u.Id == id); if (user is null) { Console.WriteLine(\"x\"); } }")]
    [InlineData("void M(int[] ids) { foreach (var id in ids) { var user = users.Find(u => u.Id == id); if (user is null) continue; Use(user); } }")]
    [InlineData("void M(int id) { var user = users.FirstOrDefault(u => u.Id == id); if (user is null) return; Use(user); }")]
    [InlineData("void M(int[] ids) { foreach (var id in ids) { var user = users.Find(u => u.Id == id); if (user is null) { break; } Use(user); } }")]
    public void Apply_ignores_a_missing_result_that_is_handled_or_passed_on(string member)
    {
        Assert.Empty(Run(member).Findings);
    }

    [Fact]
    public void Apply_ignores_test_files()
    {
        Assert.Empty(Run("void M(int id) { var user = users.FirstOrDefault(u => u.Id == id); if (user == null) logger.LogWarning(\"x\"); }", "UserTests.cs").Findings);
    }

    private static int Column(string source, string at)
    {
        var index = source.IndexOf(at, source.IndexOf("void Use(", StringComparison.Ordinal), StringComparison.Ordinal);
        return index - source.LastIndexOf('\n', index);
    }

    private static (IReadOnlyList<Finding> Findings, string Source) Run(string member, string path = "Repo.cs")
    {
        var source = $$"""
            using System;
            using System.Collections.Generic;
            using System.Linq;
            using System.Threading.Tasks;
            using Microsoft.Extensions.Logging;

            {{LoggingStubs.Source}}

            class User
            {
                public int Id { get; set; }

                public string Name { get; set; } = "";

                public List<User> Friends { get; } = [];
            }

            class C
            {
                private readonly List<User> users = [];

                private readonly ILogger logger = null!;

                static void Use(User user)
                {
                }

                static void Notify(int id)
                {
                }

                static User Missing(int id) => new();

                static User? Load(int id) => null;

                {{member}}
            }
            """;
        var ctx = MatchFixtures.Context(source, path: path);
        LookupSilentFallbackPattern.Apply(ctx, MatchFixtures.Id);
        return (ctx.Findings, source);
    }
}
