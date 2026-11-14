// Copyright (c) qlcheck contributors.
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// Rows about logger calls: message templates, placeholders, and logging caught exceptions (plan 13 split them
// out of SymbolPatterns).
internal static class LogPatterns
{
    private const string LoggerInterfaceName = "ILogger";

    private const string InformationMethodName = "Information";

    private const string LogMethodName = "Log";

    private const string LogErrorMethodName = "LogError";

    private const string LogCriticalMethodName = "LogCritical";

    private const string PlaceholderPatternText = @"\{[@$]?([A-Za-z_][A-Za-z0-9_]*|[0-9]+)(?:,-?[0-9]+)?(?::[^}]*)?\}";

    private static readonly Regex PlaceholderPattern = new(PlaceholderPatternText, RegexOptions.Compiled);

    private static bool IsLoggerCall(WalkContext ctx, InvocationExpressionSyntax invocation, string methodName) =>
        Names.Invocation(invocation) == methodName
        && invocation.Expression is MemberAccessExpressionSyntax member
        && Symbols.Implements(Symbols.TypeOf(ctx, member.Expression), LoggerInterfaceName);

    private static string? TemplateArgument(InvocationExpressionSyntax invocation)
    {
        var index = TemplateArgumentIndex(invocation);
        return index < 0 ? null : ((LiteralExpressionSyntax)invocation.ArgumentList.Arguments[index].Expression).Token.ValueText;
    }

    private static int TemplateArgumentIndex(InvocationExpressionSyntax invocation)
    {
        for (var i = 0; i < invocation.ArgumentList.Arguments.Count; i++)
        {
            if (invocation.ArgumentList.Arguments[i].Expression is LiteralExpressionSyntax literal
                && literal.IsKind(SyntaxKind.StringLiteralExpression))
            {
                return i;
            }
        }

        return -1;
    }

    private static List<string> ExtractPlaceholders(string template) =>
        PlaceholderPattern.Matches(template).Select(match => match.Groups[1].Value).ToList();

    private sealed record LogCall(InvocationExpressionSyntax Invocation, int TemplateIndex, string? Template, List<string> Placeholders);

    private static readonly ConditionalWeakTable<WalkContext, List<LogCall>> LogCallCache = new();

    private static List<LogCall> LogCalls(WalkContext ctx)
    {
        if (LogCallCache.TryGetValue(ctx, out var cached))
        {
            return cached;
        }

        var calls = new List<LogCall>();
        foreach (var node in ctx.Nodes(SyntaxKind.InvocationExpression))
        {
            if (node is not InvocationExpressionSyntax invocation || !IsLoggerCall(ctx, invocation, InformationMethodName))
            {
                continue;
            }

            var templateIndex = TemplateArgumentIndex(invocation);
            var template = TemplateArgument(invocation);
            var placeholders = template is null ? [] : ExtractPlaceholders(template);
            calls.Add(new LogCall(invocation, templateIndex, template, placeholders));
        }

        LogCallCache.Add(ctx, calls);
        return calls;
    }

    public static void ConstantLogTemplate(WalkContext ctx, string id)
    {
        foreach (var call in LogCalls(ctx))
        {
            if (call.Invocation.ArgumentList.Arguments.Count > 0 && call.Template is null)
            {
                ctx.Report(id, call.Invocation);
            }
        }
    }

    public static void LogArgumentPosition(WalkContext ctx, string id)
    {
        foreach (var call in LogCalls(ctx))
        {
            if (call.TemplateIndex < 0 || call.Template is null)
            {
                continue;
            }

            var argumentCount = call.Invocation.ArgumentList.Arguments.Count - call.TemplateIndex - 1;
            if (call.Placeholders.Count != argumentCount)
            {
                ctx.Report(id, call.Invocation);
            }
        }
    }

    public static void LogPlaceholderOrder(WalkContext ctx, string id)
    {
        foreach (var call in LogCalls(ctx))
        {
            if (call.Template is null)
            {
                continue;
            }

            var numeric = call.Placeholders
                .Where(placeholder => int.TryParse(placeholder, CultureInfo.InvariantCulture, out _))
                .Select(int.Parse)
                .ToList();
            if (numeric.Count > 1 && !IsAscending(numeric))
            {
                ctx.Report(id, call.Invocation);
            }
        }
    }

    private static bool IsAscending(List<int> values)
    {
        for (var i = 1; i < values.Count; i++)
        {
            if (values[i] <= values[i - 1])
            {
                return false;
            }
        }

        return true;
    }

    public static void LogPlaceholderPascalCase(WalkContext ctx, string id)
    {
        foreach (var call in LogCalls(ctx))
        {
            if (call.Template is null)
            {
                continue;
            }

            var hasBadCasing = call.Placeholders.Exists(name => !int.TryParse(name, CultureInfo.InvariantCulture, out _) && !TypeFacts.IsPascal(name));
            if (hasBadCasing)
            {
                ctx.Report(id, call.Invocation);
            }
        }
    }

    public static void LogTemplateSyntax(WalkContext ctx, string id)
    {
        foreach (var call in LogCalls(ctx))
        {
            if (call.Template is not null && !HasBalancedPlaceholders(call.Template))
            {
                ctx.Report(id, call.Invocation);
            }
        }
    }

    private static bool HasBalancedPlaceholders(string template)
    {
        var depth = 0;
        foreach (var ch in template)
        {
            if (ch == '{')
            {
                depth++;
                continue;
            }

            if (ch != '}')
            {
                continue;
            }

            depth--;
            if (depth < 0)
            {
                return false;
            }
        }

        return depth == 0;
    }

    public static void UniqueLogPlaceholder(WalkContext ctx, string id)
    {
        foreach (var call in LogCalls(ctx))
        {
            if (call.Template is null)
            {
                continue;
            }

            if (call.Placeholders.Count != call.Placeholders.Distinct(StringComparer.Ordinal).Count())
            {
                ctx.Report(id, call.Invocation);
            }
        }
    }

    public static void LogCaughtException(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.CatchClause))
        {
            if (node is not CatchClauseSyntax catchClause
                || catchClause.Declaration is not { } declaration
                || string.IsNullOrEmpty(declaration.Identifier.Text)
                || catchClause.Block is null)
            {
                continue;
            }

            var exceptionName = declaration.Identifier.Text;
            foreach (var invocation in catchClause.Block.DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                if (!IsLoggerCall(ctx, invocation, LogMethodName))
                {
                    continue;
                }

                var referencesException = invocation.ArgumentList.Arguments.Any(argument =>
                    argument.Expression.DescendantNodesAndSelf()
                        .OfType<IdentifierNameSyntax>()
                        .Any(name => name.Identifier.Text == exceptionName));
                if (!referencesException)
                {
                    ctx.Report(id, invocation);
                }
            }
        }
    }

    public static void LogOrRethrow(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.CatchClause))
        {
            if (node is not CatchClauseSyntax catchClause || catchClause.Block is null)
            {
                continue;
            }

            var hasLog = catchClause.Block.DescendantNodes()
                .OfType<InvocationExpressionSyntax>()
                .Any(invocation => IsLoggerCall(ctx, invocation, LogMethodName));
            var hasRethrow = catchClause.Block.DescendantNodes().OfType<ThrowStatementSyntax>().Any();
            if (hasLog && hasRethrow)
            {
                ctx.Report(id, catchClause);
            }
        }
    }

    public static void AzureFunctionLogsFailure(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.CatchClause))
        {
            if (node is not CatchClauseSyntax clause || !QuietPatterns.IsAzureFunctionMember(clause))
            {
                continue;
            }

            var logsFailure = clause.Block.DescendantNodes()
                .OfType<InvocationExpressionSyntax>()
                .Any(invocation => IsLoggerCall(ctx, invocation, LogErrorMethodName)
                    || IsLoggerCall(ctx, invocation, LogCriticalMethodName));
            if (!logsFailure)
            {
                ctx.Report(id, clause);
            }
        }
    }
}
