namespace Qlcheck.Tests;

// Minimal Microsoft.Extensions.Logging, Serilog, NLog and log4net types, in their real namespaces: the platform references do
// not include them.
internal static class LoggingStubs
{
    internal const string Source = """
        namespace Microsoft.Extensions.Logging
        {
            using System;

            public enum LogLevel
            {
                Trace,
                Debug,
                Information,
                Warning,
                Error,
                Critical,
                None,
            }

            public interface ILogger
            {
                void Log(LogLevel logLevel, string message);

                bool IsEnabled(LogLevel logLevel);

                IDisposable? BeginScope(string state);
            }

            public interface ILogger<out TCategoryName> : ILogger
            {
            }

            public interface ILoggerFactory
            {
                ILogger CreateLogger(string categoryName);
            }

            public static class LoggerFactoryExtensions
            {
                public static ILogger<T> CreateLogger<T>(this ILoggerFactory factory) => null!;

                public static ILogger CreateLogger(this ILoggerFactory factory, Type type) => null!;
            }

            public static class LoggerExtensions
            {
                public static void LogDebug(this ILogger logger, string? message, params object?[] args)
                {
                }

                public static void LogInformation(this ILogger logger, string? message, params object?[] args)
                {
                }

                public static void LogWarning(this ILogger logger, string? message, params object?[] args)
                {
                }

                public static void LogWarning(this ILogger logger, Exception? exception, string? message, params object?[] args)
                {
                }

                public static void LogError(this ILogger logger, string? message, params object?[] args)
                {
                }

                public static void LogError(this ILogger logger, Exception? exception, string? message, params object?[] args)
                {
                }

                public static IDisposable? BeginScope(this ILogger logger, string messageFormat, params object?[] args) => null;
            }

            [AttributeUsage(AttributeTargets.Method)]
            public sealed class LoggerMessageAttribute : Attribute
            {
                public LogLevel Level { get; set; }

                public string Message { get; set; } = "";
            }
        }

        namespace Serilog
        {
            using System;

            public interface ILogger
            {
                ILogger ForContext<TSource>();

                void Information(string messageTemplate, params object?[] propertyValues);

                void Warning(string messageTemplate, params object?[] propertyValues);

                void Error(string messageTemplate, params object?[] propertyValues);

                void Error(Exception? exception, string messageTemplate, params object?[] propertyValues);
            }

            public static class Log
            {
                public static ILogger Logger { get; set; } = null!;

                public static void Information(string messageTemplate, params object?[] propertyValues)
                {
                }

                public static void Warning(string messageTemplate, params object?[] propertyValues)
                {
                }

                public static void Error(Exception? exception, string messageTemplate, params object?[] propertyValues)
                {
                }

                public static void CloseAndFlush()
                {
                }
            }
        }

        namespace NLog
        {
            using System;

            public interface ILoggerBase
            {
                string Name { get; }
            }

            public interface ILogger : ILoggerBase
            {
                void Info(string message);

                void Warn(string message);

                void Error(Exception? exception, string message);
            }

            public class Logger : ILogger
            {
                public string Name => "";

                public void Info(string message)
                {
                }

                public void Warn(string message)
                {
                }

                public void Error(Exception? exception, string message)
                {
                }

                public void Flush()
                {
                }
            }

            public static class LogManager
            {
                public static Logger GetCurrentClassLogger() => new();

                public static Logger GetLogger(string name, Type loggerType) => new();
            }
        }

        namespace log4net
        {
            using System;

            public interface ILog
            {
                void Info(object message);
            }

            public static class LogManager
            {
                public static ILog GetLogger(Type type) => null!;
            }
        }
        """;
}
