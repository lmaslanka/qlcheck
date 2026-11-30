using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class ExceptionLosesCausePatternTests
{
    [Theory]
    [InlineData("catch (FormatException ex) { throw new InvalidOperationException(ex.Message); }", "new InvalidOperationException(ex.Message, ex)")]
    [InlineData("catch (FormatException ex) { throw new InvalidOperationException(\"text\"); }", "new InvalidOperationException(\"text\", ex)")]
    [InlineData("catch (FormatException ex) { throw new ArgumentException(\"bad\", nameof(value)); }", "new ArgumentException(\"bad\", nameof(value), ex)")]
    [InlineData("catch (FormatException error) { return value ?? throw new InvalidOperationException(\"text\"); }", "new InvalidOperationException(\"text\", error)")]
    public void Apply_reports_a_new_exception_that_drops_the_caught_one_with_a_replacement(string handler, string replacement)
    {
        var finding = Assert.Single(Run(handler));
        Assert.Equal(replacement, finding.Replacement);
    }

    [Theory]
    [InlineData("catch (FormatException) { throw new InvalidOperationException(\"text\"); }")]
    [InlineData("catch { throw new InvalidOperationException(\"text\"); }")]
    [InlineData("catch (FormatException ex) { throw new AppException(ex.Message); }")]
    [InlineData("catch (FormatException ex) { throw new InvalidOperationException(); }")]
    public void Apply_reports_without_a_replacement_when_none_compiles(string handler)
    {
        var finding = Assert.Single(Run(handler));
        Assert.Null(finding.Replacement);
    }

    [Fact]
    public void Apply_says_what_a_copied_message_loses()
    {
        var finding = Assert.Single(Run("catch (FormatException ex) { throw new InvalidOperationException(ex.Message); }"));
        Assert.Contains("It copies `ex.Message` but drops the exception's type and stack trace.", finding.Message);
    }

    [Theory]
    [InlineData("catch (FormatException ex) { throw new InvalidOperationException(\"text\", ex); }")]
    [InlineData("catch (FormatException ex) { throw new InvalidOperationException(\"text\", ex.InnerException); }")]
    [InlineData("catch (FormatException ex) { throw new AggregateException(ex); }")]
    [InlineData("catch (FormatException) { throw; }")]
    [InlineData("catch (FormatException ex) { throw ex; }")]
    [InlineData("catch (FormatException ex) { throw Wrap(ex); }")]
    [InlineData("catch (FormatException) { Func<string> later = () => throw new InvalidOperationException(\"text\"); return later(); }")]
    [InlineData("catch (FormatException) { throw new SocketException(10061); }")]
    public void Apply_ignores_throws_that_keep_the_cause_or_cannot_take_one(string handler)
    {
        Assert.Empty(Run(handler));
    }

    [Fact]
    public void Apply_ignores_a_throw_outside_a_catch()
    {
        Assert.Empty(Run("finally { if (value is null) throw new InvalidOperationException(\"text\"); }"));
    }

    [Fact]
    public void Apply_ignores_test_files()
    {
        Assert.Empty(Run("catch (FormatException ex) { throw new InvalidOperationException(ex.Message); }", "ParserTests.cs"));
    }

    private static IReadOnlyList<Finding> Run(string handler, string path = "Repo.cs")
    {
        var ctx = MatchFixtures.Context(
            $$"""
            using System;
            using System.Net.Sockets;

            class AppException : Exception
            {
                public AppException(string message)
                    : base(message)
                {
                }
            }

            class C
            {
                string M(string? value)
                {
                    try
                    {
                        return int.Parse(value!).ToString();
                    }
                    {{handler}}
                }

                static Exception Wrap(Exception inner) => new InvalidOperationException("wrapped", inner);
            }
            """,
            path: path);
        ExceptionLosesCausePattern.Apply(ctx, MatchFixtures.Id);
        return ctx.Findings;
    }
}
