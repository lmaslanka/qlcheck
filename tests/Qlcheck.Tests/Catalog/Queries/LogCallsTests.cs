using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Tests;

public sealed class LogCallsTests
{
    [Theory]
    [InlineData("mel.Log(LogLevel.Warning, \"x\")")]
    [InlineData("mel.LogWarning(\"x\")")]
    [InlineData("typed.LogError(new Exception(), \"x\")")]
    [InlineData("Messages.Saved(mel, \"n\")")]
    [InlineData("Serilog.Log.Warning(\"x\")")]
    [InlineData("Serilog.Log.Error(new Exception(), \"x\")")]
    [InlineData("serilog.Information(\"x\")")]
    [InlineData("nlog.Warn(\"x\")")]
    [InlineData("nlogInterface.Error(null, \"x\")")]
    public void Is_accepts_microsoft_serilog_and_nlog_logging_calls(string call)
    {
        Assert.True(Is(call));
    }

    [Theory]
    [InlineData("Console.WriteLine(\"x\")")]
    [InlineData("Log(\"x\")")]
    [InlineData("own.Log(\"x\")")]
    [InlineData("mel.IsEnabled(LogLevel.Warning)")]
    [InlineData("mel.BeginScope(\"x\")")]
    [InlineData("serilog.ForContext<C>()")]
    [InlineData("Serilog.Log.CloseAndFlush()")]
    [InlineData("nlog.Flush()")]
    public void Is_rejects_other_calls(string call)
    {
        Assert.False(Is(call));
    }

    private static bool Is(string call)
    {
        var ctx = MatchFixtures.Context($$"""
            using System;
            using Microsoft.Extensions.Logging;

            {{LoggingStubs.Source}}

            interface IOwnLogger
            {
                void Log(string message);
            }

            static class Messages
            {
                [LoggerMessage(Level = LogLevel.Information, Message = "Saved {Name}")]
                public static void Saved(ILogger logger, string name)
                {
                }
            }

            class C
            {
                void M(ILogger mel, ILogger<C> typed, Serilog.ILogger serilog, NLog.Logger nlog, NLog.ILogger nlogInterface, IOwnLogger own)
                {
                    {{call}};
                }

                static void Log(string message)
                {
                }
            }
            """);
        var invocation = ctx.Tree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>().Last(node => node.Parent is ExpressionStatementSyntax);
        Assert.DoesNotContain(ctx.Model.GetDiagnostics(), diagnostic => diagnostic.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error);
        return LogCalls.Is(ctx.Model, invocation);
    }
}
