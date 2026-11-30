// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// redundant-contains-guard (plan 16): an `if` with no `else` whose condition is a Contains/ContainsKey guard and whose
// then-branch starts with a call that already handles both cases:
// - `!s.Contains(x)` then `s.Add(x)` on an ISet<T> whose Add returns bool;
// - `c.Contains(x)` then `c.Remove(x)`, and `d.ContainsKey(k)` then `d.Remove(k)`, whose Remove returns bool;
// - `!d.ContainsKey(k)` then `d.Add(k, v)` or `d[k] = v` with a stable `v`, when `d.TryAdd(k, v)` can be called (D2).
// When the branch is only that call, the replacement is the call alone; otherwise the detail names `if (call)` (D3).
internal static class RedundantContainsGuardPattern
{
    private const string AddMethod = "Add";

    private const string RemoveMethod = "Remove";

    private const string TryAddMethod = "TryAdd";

    private const string SetType = "System.Collections.Generic.ISet`1";

    private const int TryAddArity = 2;

    public static void Apply(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.IfStatement))
        {
            var ifStatement = (IfStatementSyntax)node;
            if (ifStatement.Else is not null
                || LookupGuards.Read(ctx.Model, ifStatement.Condition) is not { } guard
                || Statements(ifStatement.Statement) is not [ExpressionStatementSyntax first, ..] statements
                || Fix(ctx, guard, first.Expression) is not { } call)
            {
                continue;
            }

            if (statements.Count == 1)
            {
                ctx.ReportCustom(id, ifStatement, $"{ctx.Message(id)} `{call};` alone does the same.", $"{call};");
            }
            else
            {
                ctx.ReportCustom(id, ifStatement, $"{ctx.Message(id)} Use `if ({call})` to run the rest only when it changed the collection.");
            }
        }
    }

    // A block's statements, or the one statement. Not `[statement]`: in this conditional it would become a new
    // SyntaxList holding a detached copy of the node.
    private static IReadOnlyList<StatementSyntax> Statements(StatementSyntax statement) =>
        statement is BlockSyntax block ? block.Statements : new[] { statement };

    // The single call that replaces the guard and the statement, or null when the statement is not redundant.
    private static string? Fix(WalkContext ctx, LookupGuard guard, ExpressionSyntax statement) =>
        statement switch
        {
            InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax member } invocation
                when LookupGuards.Same(member.Expression, guard.Receiver) => CallFix(ctx, guard, invocation, member),
            AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression, Left: ElementAccessExpressionSyntax { ArgumentList.Arguments: [var key] } access } assignment
                when guard is { Negated: true, OnDictionary: true }
                && LookupGuards.Same(access.Expression, guard.Receiver)
                && LookupGuards.Same(key.Expression, guard.Item) => TryAdd(ctx, guard, assignment.Right),
            _ => null,
        };

    private static string? CallFix(WalkContext ctx, LookupGuard guard, InvocationExpressionSyntax invocation, MemberAccessExpressionSyntax member)
    {
        var arguments = invocation.ArgumentList.Arguments;
        if (ctx.Model.GetSymbolInfo(invocation).Symbol is not IMethodSymbol method
            || arguments.Count == 0
            || !LookupGuards.Same(arguments[0].Expression, guard.Item))
        {
            return null;
        }

        var returnsBool = method.ReturnType.SpecialType == SpecialType.System_Boolean && arguments.Count == 1;
        return (method.Name, guard.Negated, guard.OnDictionary) switch
        {
            (AddMethod, true, false) when returnsBool && Symbols.Is(ctx.Model.GetTypeInfo(member.Expression).Type, SetType) => invocation.ToString(),
            (RemoveMethod, false, _) when returnsBool => invocation.ToString(),
            (AddMethod, true, true) when arguments.Count == TryAddArity => TryAdd(ctx, guard, arguments[1].Expression),
            _ => null,
        };
    }

    private static string? TryAdd(WalkContext ctx, LookupGuard guard, ExpressionSyntax value)
    {
        var receiverType = ctx.Model.GetTypeInfo(guard.Receiver).Type;
        var canTryAdd = receiverType is not null && ctx.Model
            .LookupSymbols(guard.Call.SpanStart, receiverType, TryAddMethod, includeReducedExtensionMethods: true)
            .OfType<IMethodSymbol>()
            .Any(method => method.Parameters.Length == TryAddArity);
        return canTryAdd && LookupGuards.IsStable(value)
            ? $"{guard.Receiver}.{TryAddMethod}({guard.Item}, {value})"
            : null;
    }
}
