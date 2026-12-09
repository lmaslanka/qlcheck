// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// prefer-awaitable (plan 31, D8): `t.Result` or `t.Wait(...)` on a `Task` (or a type derived from it) whose innermost
// enclosing function (method, local function, lambda or anonymous method) is `async`. Skipped: `.Result` on a local,
// parameter or field awaited earlier in the same function, directly or as an argument of an awaited
// `Task.WhenAll`/`Task.WhenAny`, and not written since. `GetAwaiter().GetResult()` stays with `no-blocking-async`.
// Finding on the member access or the call. Replacement: `await t` for a `.Result` that is a whole initializer,
// argument, return value or statement, `(await t)` elsewhere, `await t` for a parameterless `t.Wait()` statement; none
// for another `Wait` or inside a `lock`.
internal static class PreferAwaitablePattern
{
    private const string TaskType = "System.Threading.Tasks.Task";

    private const string ResultProperty = "Result";

    private const string WaitMethod = "Wait";

    private const string ConfigureAwaitMethod = "ConfigureAwait";

    private static readonly HashSet<string> Combinators = new(StringComparer.Ordinal) { "WhenAll", "WhenAny" };

    public static void Apply(WalkContext ctx, string id)
    {
        foreach (var access in ctx.Nodes(SyntaxKind.SimpleMemberAccessExpression).OfType<MemberAccessExpressionSyntax>())
        {
            if (Symbols.Is(ctx.Model.GetTypeInfo(access.Expression).Type, TaskType) && Function(access) is { } function && IsAsync(function))
            {
                ReportBlocking(ctx, id, access, function);
            }
        }
    }

    private static void ReportBlocking(WalkContext ctx, string id, MemberAccessExpressionSyntax access, SyntaxNode function)
    {
        if (access.Name.Identifier.ValueText == ResultProperty)
        {
            if (ctx.Model.GetSymbolInfo(access).Symbol is IPropertySymbol && !WasAwaited(ctx.Model, access, function))
            {
                ctx.ReportWith(id, access, InLock(access, function) ? null : ResultReplacement(access));
            }
        }
        else if (access is { Name.Identifier.ValueText: WaitMethod, Parent: InvocationExpressionSyntax call } && call.Expression == access)
        {
            ctx.ReportWith(id, call, WaitReplacement(call, access, function));
        }
        else
        {
            return;
        }
    }

    private static SyntaxNode? Function(SyntaxNode node) =>
        node.Ancestors().FirstOrDefault(ancestor => ancestor is BaseMethodDeclarationSyntax or AccessorDeclarationSyntax or LocalFunctionStatementSyntax or AnonymousFunctionExpressionSyntax);

    private static bool IsAsync(SyntaxNode function) =>
        function switch
        {
            BaseMethodDeclarationSyntax method => method.Modifiers.Any(SyntaxKind.AsyncKeyword),
            LocalFunctionStatementSyntax local => local.Modifiers.Any(SyntaxKind.AsyncKeyword),
            AnonymousFunctionExpressionSyntax lambda => lambda.AsyncKeyword.IsKind(SyntaxKind.AsyncKeyword),
            _ => false,
        };

    private static bool InLock(SyntaxNode node, SyntaxNode function) =>
        node.Ancestors().TakeWhile(ancestor => ancestor != function).Any(ancestor => ancestor is LockStatementSyntax);

    // D8: the task was awaited earlier in this function, alone or through `WhenAll`/`WhenAny`, and not written since.
    private static bool WasAwaited(SemanticModel model, MemberAccessExpressionSyntax access, SyntaxNode function)
    {
        if (model.GetSymbolInfo(access.Expression).Symbol is not { Kind: SymbolKind.Local or SymbolKind.Parameter or SymbolKind.Field } task)
        {
            return false;
        }

        return function.DescendantNodes().OfType<AwaitExpressionSyntax>()
            .Where(awaited => awaited.Span.End <= access.SpanStart && Function(awaited) == function)
            .Any(awaited => Awaits(model, Unconfigured(awaited.Expression), task) && !LocalFacts.WrittenBetween(model, task, awaited, access));
    }

    private static ExpressionSyntax Unconfigured(ExpressionSyntax operand) =>
        operand is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: ConfigureAwaitMethod, Expression: var task } } ? task : operand;

    private static bool Awaits(SemanticModel model, ExpressionSyntax operand, ISymbol task) =>
        IsSymbol(model, operand, task)
        || (operand is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: var name } } combinator
            && Combinators.Contains(name)
            && combinator.ArgumentList.Arguments.Any(argument => IsSymbol(model, argument.Expression, task)));

    private static bool IsSymbol(SemanticModel model, ExpressionSyntax expression, ISymbol symbol) =>
        SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(expression).Symbol, symbol);

    private static string ResultReplacement(MemberAccessExpressionSyntax access)
    {
        var awaited = $"await {access.Expression}";
        return access.Parent is EqualsValueClauseSyntax or ArgumentSyntax or ReturnStatementSyntax or ArrowExpressionClauseSyntax or ExpressionStatementSyntax
            ? awaited
            : $"({awaited})";
    }

    private static string? WaitReplacement(InvocationExpressionSyntax call, MemberAccessExpressionSyntax access, SyntaxNode function) =>
        call is { ArgumentList.Arguments.Count: 0, Parent: ExpressionStatementSyntax } && !InLock(call, function)
            ? $"await {access.Expression}"
            : null;
}
