// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// catch-hides-failure (plan 20, D1): a catch-all with no filter, `catch` or `catch (SystemException ...)`, whose block
// has statements and no `throw`, and that either
// - ends with a `return` of `null`, `default` or an empty value (`EmptyValues`): "returns a default value"; or
// - logs (`LogCalls`) and then falls through, `continue`s, `break`s or `return;`s, while its `try` block contains a
//   Lookup: "logs and carries on" (D3; `return;` as decided for plan 20's D9).
// `catch (Exception ...)` is left to `no-catch-exception` (D7), by the same name test, so a catch gets one of the two
// Findings. Entry points where catching everything is the job are skipped (D4): `Main`, `BackgroundService
// .ExecuteAsync` overrides, middleware, `IExceptionHandler.TryHandleAsync` and Azure Functions. Test files are
// skipped. Finding on the `catch` keyword, with the shape as detail; no replacement.
internal static class CatchHidesFailurePattern
{
    private const string ExceptionName = "Exception";

    private const string SystemExceptionType = "System.SystemException";

    private const string MainMethod = "Main";

    private const string ExecuteAsyncMethod = "ExecuteAsync";

    private const string InvokeMethod = "Invoke";

    private const string InvokeAsyncMethod = "InvokeAsync";

    private const string TryHandleAsyncMethod = "TryHandleAsync";

    private const string BackgroundServiceType = "Microsoft.Extensions.Hosting.BackgroundService";

    private const string MiddlewareInterface = "Microsoft.AspNetCore.Http.IMiddleware";

    private const string HttpContextType = "Microsoft.AspNetCore.Http.HttpContext";

    private const string ExceptionHandlerInterface = "Microsoft.AspNetCore.Diagnostics.IExceptionHandler";

    private const string ReturnsDefault = "It returns a default value, so the caller cannot tell that it failed.";

    private const string LogsAndCarriesOn = "It logs and carries on, so a missing or duplicate record becomes a log line.";

    public static void Apply(WalkContext ctx, string id)
    {
        if (ctx.IsTestFile)
        {
            return;
        }

        foreach (var node in ctx.Nodes(SyntaxKind.CatchClause))
        {
            var clause = (CatchClauseSyntax)node;
            if (!IsCandidate(ctx.Model, clause) || Shape(ctx.Model, clause) is not { } detail || IsEntryPoint(ctx.Model, clause))
            {
                continue;
            }

            ctx.ReportCustom(id, clause.CatchKeyword, $"{ctx.Message(id)} {detail}");
        }
    }

    // `catch` or `catch (SystemException ...)` with no filter. `catch (Exception ...)` belongs to no-catch-exception.
    private static bool IsCatchAll(SemanticModel model, CatchClauseSyntax clause) =>
        clause.Filter is null
        && (clause.Declaration is null
            || (CatchFacts.CatchType(clause) != ExceptionName
                && model.GetTypeInfo(clause.Declaration.Type).Type is { } type
                && Symbols.QualifiedName(type) == SystemExceptionType));

    // A catch-all whose block has statements and never throws.
    private static bool IsCandidate(SemanticModel model, CatchClauseSyntax clause) =>
        IsCatchAll(model, clause)
        && clause.Block.Statements.Count > 0
        && !clause.Block.DescendantNodes().Any(child => child is ThrowStatementSyntax or ThrowExpressionSyntax);

    private static string? Shape(SemanticModel model, CatchClauseSyntax clause)
    {
        var last = clause.Block.Statements[^1];
        if (last is ReturnStatementSyntax { Expression: { } value } && EmptyValues.Is(model, value))
        {
            return ReturnsDefault;
        }

        var carriesOn = last is ContinueStatementSyntax or BreakStatementSyntax or ReturnStatementSyntax { Expression: null } or ExpressionStatementSyntax;
        var logs = clause.Block.DescendantNodes().OfType<InvocationExpressionSyntax>().Any(call => LogCalls.Is(model, call));
        var tryBlock = ((TryStatementSyntax)clause.Parent!).Block;
        var looksUp = tryBlock.DescendantNodes().OfType<InvocationExpressionSyntax>().Any(call => Lookups.Kind(model, call) is not null);
        return carriesOn && logs && looksUp ? LogsAndCarriesOn : null;
    }

    // Main, a BackgroundService.ExecuteAsync override, middleware, an IExceptionHandler, or an Azure Function (D4).
    private static bool IsEntryPoint(SemanticModel model, CatchClauseSyntax clause)
    {
        if (QuietPatterns.IsAzureFunctionMember(clause) || clause.Ancestors().Any(ancestor => ancestor is GlobalStatementSyntax))
        {
            return true;
        }

        if (clause.FirstAncestorOrSelf<MethodDeclarationSyntax>() is not { } declaration
            || model.GetDeclaredSymbol(declaration) is not { } method)
        {
            return false;
        }

        var type = method.ContainingType;
        return method switch
        {
            { Name: MainMethod, IsStatic: true } => true,
            { Name: ExecuteAsyncMethod, IsOverride: true } => Symbols.Is(type, BackgroundServiceType),
            { Name: TryHandleAsyncMethod } => Symbols.Is(type, ExceptionHandlerInterface),
            { Name: InvokeAsyncMethod } when Symbols.Is(type, MiddlewareInterface) => true,
            { Name: InvokeMethod or InvokeAsyncMethod } => method.Parameters.Any(parameter => Symbols.QualifiedName(parameter.Type) == HttpContextType),
            _ => false,
        };
    }
}
