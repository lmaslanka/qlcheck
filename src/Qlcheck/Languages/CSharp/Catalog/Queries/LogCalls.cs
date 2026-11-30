// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// Whether a call writes a log entry (plan 20, D5), resolved by symbol:
// - Microsoft.Extensions.Logging: `Log` on an `ILogger`, a `Log...` extension in `LoggerExtensions`, or a method
//   marked `[LoggerMessage]` (source-generated logging);
// - Serilog: a level method (`Write`, `Verbose` ... `Fatal`) on a `Serilog.ILogger` or the static `Serilog.Log`;
// - NLog: a level method (`Log`, `Trace` ... `Fatal`, `ConditionalDebug`, `ConditionalTrace`) on an `NLog.ILoggerBase`.
// Scopes, `IsEnabled`, `ForContext`, flushing and other libraries are not log calls.
internal static class LogCalls
{
    private const string MicrosoftLogger = "Microsoft.Extensions.Logging.ILogger";

    private const string MicrosoftExtensions = "Microsoft.Extensions.Logging.LoggerExtensions";

    private const string LoggerMessageAttribute = "Microsoft.Extensions.Logging.LoggerMessageAttribute";

    private const string SerilogLogger = "Serilog.ILogger";

    private const string SerilogLog = "Serilog.Log";

    private const string NLogLoggerBase = "NLog.ILoggerBase";

    private const string LogMethod = "Log";

    private static readonly HashSet<string> SerilogLevels = new(StringComparer.Ordinal)
    {
        "Write", "Verbose", "Debug", "Information", "Warning", "Error", "Fatal",
    };

    private static readonly HashSet<string> NLogLevels = new(StringComparer.Ordinal)
    {
        "Log", "Trace", "Debug", "Info", "Warn", "Error", "Fatal", "ConditionalDebug", "ConditionalTrace",
    };

    public static bool Is(SemanticModel model, InvocationExpressionSyntax invocation) =>
        model.GetSymbolInfo(invocation).Symbol is IMethodSymbol called && IsLogMethod(called.ReducedFrom ?? called);

    private static bool IsLogMethod(IMethodSymbol method) =>
        IsMicrosoft(method) || IsSerilog(method) || IsNLog(method);

    private static bool IsMicrosoft(IMethodSymbol method) =>
        (method.Name == LogMethod && Symbols.Is(method.ContainingType, MicrosoftLogger))
        || (method.Name.StartsWith(LogMethod, StringComparison.Ordinal) && Symbols.QualifiedName(method.ContainingType) == MicrosoftExtensions)
        || method.GetAttributes().Any(attribute => attribute.AttributeClass is { } type && Symbols.QualifiedName(type) == LoggerMessageAttribute);

    private static bool IsSerilog(IMethodSymbol method) =>
        SerilogLevels.Contains(method.Name)
        && (Symbols.Is(method.ContainingType, SerilogLogger) || Symbols.QualifiedName(method.ContainingType) == SerilogLog);

    private static bool IsNLog(IMethodSymbol method) =>
        NLogLevels.Contains(method.Name) && Symbols.Is(method.ContainingType, NLogLoggerBase);
}
