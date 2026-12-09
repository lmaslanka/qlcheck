// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// configure-await-false (plan 31, opt-in; D3, D4, D5, D7): an `await` expression whose operand is a `Task`,
// `Task<T>`, `ValueTask` or `ValueTask<T>` by qualified name, so `ConfiguredTaskAwaitable`, `Task.Yield()` and custom
// awaitables are not candidates, and `await foreach`/`await using` are statements, not await expressions. Skipped:
// the completed wraps `redundant-task-wrap` reports, test files, and every file of a compilation that is not
// `LibraryCode`. Finding on the `await`; replacement: the `await` with `.ConfigureAwait(false)` after its operand,
// parenthesised unless it is a primary expression.
internal static class ConfigureAwaitFalsePattern
{
    private static readonly HashSet<string> TaskTypes = new(StringComparer.Ordinal)
    {
        "System.Threading.Tasks.Task",
        "System.Threading.Tasks.Task`1",
        "System.Threading.Tasks.ValueTask",
        "System.Threading.Tasks.ValueTask`1",
    };

    public static void Apply(WalkContext ctx, string id)
    {
        if (ctx.IsTestFile || !LibraryCode.Is(ctx.Model.Compilation))
        {
            return;
        }

        foreach (var awaited in ctx.Nodes(SyntaxKind.AwaitExpression).OfType<AwaitExpressionSyntax>())
        {
            if (ctx.Model.GetTypeInfo(awaited.Expression).Type is { } type
                && TaskTypes.Contains(Symbols.QualifiedName(type))
                && !RedundantTaskWrapPattern.IsCompletedWrap(ctx.Model, awaited.Expression))
            {
                ctx.ReportWith(id, awaited, $"await {Receiver(awaited.Expression)}.ConfigureAwait(false)");
            }
        }
    }

    private static string Receiver(ExpressionSyntax operand) =>
        operand is InvocationExpressionSyntax or MemberAccessExpressionSyntax or SimpleNameSyntax or ParenthesizedExpressionSyntax or ElementAccessExpressionSyntax or ObjectCreationExpressionSyntax
            ? operand.ToString()
            : $"({operand})";
}
