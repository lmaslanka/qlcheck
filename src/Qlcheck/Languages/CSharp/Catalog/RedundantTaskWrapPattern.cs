// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// redundant-task-wrap (plan 19): an `await` whose operand is, by symbol, `Task.FromResult(e)`,
// `ValueTask.FromResult(e)`, `new ValueTask<T>(e)` (the constructor taking a `T`), `Task.CompletedTask` or
// `ValueTask.CompletedTask`. The Finding is on the `await`; the `FromResult` and `ValueTask<T>` forms get `e` as
// replacement. `await Task.Run(...)` with a lambda that is not `async` is reported only directly in an action method
// of a `Microsoft.AspNetCore.Mvc.ControllerBase` type (D3), where the hop to the thread pool frees no thread; UI code
// needs it. Test files are included (D7).
internal static class RedundantTaskWrapPattern
{
    private const string FromResultMethod = "FromResult";

    private const string CompletedTaskProperty = "CompletedTask";

    private const string RunMethod = "Run";

    private const string TaskType = "System.Threading.Tasks.Task";

    private const string ValueTaskType = "System.Threading.Tasks.ValueTask";

    private const string GenericValueTaskType = "System.Threading.Tasks.ValueTask`1";

    private const string TaskRunDetail = "In a request handler, `Task.Run` only moves the work to another thread-pool thread and frees none: call the work directly.";

    public static void Apply(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.AwaitExpression))
        {
            var awaited = (AwaitExpressionSyntax)node;
            var operand = Unparenthesized(awaited.Expression);
            var symbol = ctx.Model.GetSymbolInfo(operand).Symbol;
            if (CompletedValue(operand, symbol) is { } value)
            {
                ctx.ReportWith(id, awaited, value.ToString());
                continue;
            }

            if (symbol is IPropertySymbol { Name: CompletedTaskProperty } property && IsTaskType(property.ContainingType))
            {
                ctx.Report(id, awaited);
                continue;
            }

            if (IsSyncTaskRun(operand, symbol) && InControllerAction(ctx, awaited))
            {
                ctx.ReportCustom(id, awaited, $"{ctx.Message(id)} {TaskRunDetail}");
            }
        }
    }

    // The await's operand is one this row reports as already complete: `configure-await-false` leaves those awaits to it
    // (plan 31, D4).
    public static bool IsCompletedWrap(SemanticModel model, ExpressionSyntax expression)
    {
        var operand = Unparenthesized(expression);
        var symbol = model.GetSymbolInfo(operand).Symbol;
        return CompletedValue(operand, symbol) is not null
            || (symbol is IPropertySymbol { Name: CompletedTaskProperty } property && IsTaskType(property.ContainingType));
    }

    // `e` of `Task.FromResult(e)`, `ValueTask.FromResult(e)` or `new ValueTask<T>(e)`.
    private static ExpressionSyntax? CompletedValue(ExpressionSyntax operand, ISymbol? symbol) =>
        (operand, symbol) switch
        {
            (InvocationExpressionSyntax { ArgumentList.Arguments: [var argument] }, IMethodSymbol { Name: FromResultMethod } method)
                when IsTaskType(method.ContainingType) => argument.Expression,
            (BaseObjectCreationExpressionSyntax { ArgumentList.Arguments: [var argument] }, IMethodSymbol { MethodKind: MethodKind.Constructor, Parameters: [var parameter] } constructor)
                when Symbols.QualifiedName(constructor.ContainingType) == GenericValueTaskType
                && constructor.ContainingType.TypeArguments is [var result]
                && SymbolEqualityComparer.Default.Equals(parameter.Type, result) => argument.Expression,
            _ => null,
        };

    private static bool IsTaskType(INamedTypeSymbol? type) =>
        type is not null && Symbols.QualifiedName(type) is TaskType or ValueTaskType;

    private static bool IsSyncTaskRun(ExpressionSyntax operand, ISymbol? symbol) =>
        operand is InvocationExpressionSyntax { ArgumentList.Arguments: [{ Expression: LambdaExpressionSyntax lambda }, ..] }
        && lambda.AsyncKeyword.IsKind(SyntaxKind.None)
        && symbol is IMethodSymbol { Name: RunMethod } method
        && Symbols.QualifiedName(method.ContainingType) == TaskType;

    // The `await` is directly in a controller action (`Controllers.IsAction`).
    private static bool InControllerAction(WalkContext ctx, AwaitExpressionSyntax awaited) =>
        awaited.Ancestors().FirstOrDefault(ancestor => ancestor is BaseMethodDeclarationSyntax or AccessorDeclarationSyntax or LocalFunctionStatementSyntax or AnonymousFunctionExpressionSyntax) is MethodDeclarationSyntax declaration
        && ctx.Model.GetDeclaredSymbol(declaration) is { } method
        && Controllers.IsAction(method);

    private static ExpressionSyntax Unparenthesized(ExpressionSyntax expression) =>
        expression is ParenthesizedExpressionSyntax parenthesized ? Unparenthesized(parenthesized.Expression) : expression;
}
