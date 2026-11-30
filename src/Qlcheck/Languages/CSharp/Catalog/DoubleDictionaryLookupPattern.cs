// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// double-dictionary-lookup (plan 16): a ContainsKey guard, then an indexer read `d[k]` of the same dictionary and key,
// in the then-branch of `if (guard)`, the right of `guard && ...`, the true arm of `guard ? ... : ...`, or the
// statements after a guard clause `if (!guard) { return; }`. Nothing may write the dictionary or the key's variables
// between the guard and the read, in source order. One Finding per guard, on the ContainsKey call, with no
// replacement: the reads must be renamed by hand.
internal static class DoubleDictionaryLookupPattern
{
    private const string GetValueOrDefaultMethod = "GetValueOrDefault";

    private const int GetValueOrDefaultArity = 2;

    // Calls on the dictionary that only read it; any other call may change it.
    private static readonly HashSet<string> ReadMethods = new(StringComparer.Ordinal)
    {
        "ContainsKey", "ContainsValue", "TryGetValue", GetValueOrDefaultMethod, "Contains",
    };

    public static void Apply(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.IfStatement)
            .Concat(ctx.Nodes(SyntaxKind.LogicalAndExpression))
            .Concat(ctx.Nodes(SyntaxKind.ConditionalExpression)))
        {
            if (Site(ctx, node) is not { } site || !ReadsAgain(ctx, site.Guard, site.Region))
            {
                continue;
            }

            ctx.ReportCustom(id, site.Guard.Call, $"{ctx.Message(id)} {Advice(ctx, site.Guard, node)}");
        }
    }

    // The guard and the nodes, in source order, where a second lookup would be redundant.
    private static (LookupGuard Guard, IEnumerable<SyntaxNode> Region)? Site(WalkContext ctx, SyntaxNode node)
    {
        var condition = node switch
        {
            IfStatementSyntax ifStatement => ifStatement.Condition,
            BinaryExpressionSyntax binary => binary.Left,
            ConditionalExpressionSyntax conditional => conditional.Condition,
            _ => null,
        };
        if (condition is null || LookupGuards.Read(ctx.Model, condition) is not { OnDictionary: true } guard)
        {
            return null;
        }

        IEnumerable<SyntaxNode>? region = (node, guard.Negated) switch
        {
            (IfStatementSyntax ifStatement, false) => [ifStatement.Statement],
            (IfStatementSyntax { Else: null } ifStatement, true) when AlwaysExits(ifStatement.Statement) => FollowingStatements(ifStatement),
            (BinaryExpressionSyntax binary, false) => [binary.Right],
            (ConditionalExpressionSyntax conditional, false) => [conditional.WhenTrue],
            _ => null,
        };
        return region is null ? null : (guard, region);
    }

    private static bool AlwaysExits(StatementSyntax statement) =>
        statement switch
        {
            BlockSyntax { Statements: [.., var last] } => AlwaysExits(last),
            ReturnStatementSyntax or ThrowStatementSyntax or ContinueStatementSyntax or BreakStatementSyntax => true,
            _ => false,
        };

    private static IEnumerable<SyntaxNode> FollowingStatements(IfStatementSyntax ifStatement) =>
        ifStatement.Parent is BlockSyntax block ? block.Statements.SkipWhile(statement => statement != ifStatement).Skip(1) : [];

    // Walks the region in source order: a read of `d[k]` before any write means the key is looked up twice.
    private static bool ReadsAgain(WalkContext ctx, LookupGuard guard, IEnumerable<SyntaxNode> region)
    {
        var watched = WatchedSymbols(ctx, guard);
        foreach (var node in region.SelectMany(part => part.DescendantNodesAndSelf()))
        {
            if (IsWrite(ctx, guard, watched, node))
            {
                return false;
            }

            if (node is ElementAccessExpressionSyntax { ArgumentList.Arguments: [var key] } access
                && LookupGuards.Same(access.Expression, guard.Receiver)
                && LookupGuards.Same(key.Expression, guard.Item))
            {
                return true;
            }
        }

        return false;
    }

    // The variables the dictionary and key expressions are read from.
    private static HashSet<ISymbol> WatchedSymbols(WalkContext ctx, LookupGuard guard) =>
        guard.Receiver.DescendantNodesAndSelf()
            .Concat(guard.Item.DescendantNodesAndSelf())
            .OfType<IdentifierNameSyntax>()
            .Select(name => ctx.Model.GetSymbolInfo(name).Symbol)
            .OfType<ISymbol>()
            .ToHashSet(SymbolEqualityComparer.Default);

    private static bool IsWrite(WalkContext ctx, LookupGuard guard, HashSet<ISymbol> watched, SyntaxNode node) =>
        node switch
        {
            AssignmentExpressionSyntax assignment => Changes(ctx, guard, watched, assignment.Left),
            PrefixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.PreIncrementExpression or (int)SyntaxKind.PreDecrementExpression } unary => Changes(ctx, guard, watched, unary.Operand),
            PostfixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.PostIncrementExpression or (int)SyntaxKind.PostDecrementExpression } unary => Changes(ctx, guard, watched, unary.Operand),
            ArgumentSyntax argument => LookupGuards.Same(argument.Expression, guard.Receiver)
                || !argument.RefKindKeyword.IsKind(SyntaxKind.None) && Changes(ctx, guard, watched, argument.Expression),
            InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax member } => LookupGuards.Same(member.Expression, guard.Receiver)
                && !ReadMethods.Contains(member.Name.Identifier.ValueText),
            _ => false,
        };

    // The target is the dictionary's element, or a variable the dictionary or key is read from.
    private static bool Changes(WalkContext ctx, LookupGuard guard, HashSet<ISymbol> watched, ExpressionSyntax target) =>
        target is ElementAccessExpressionSyntax access && LookupGuards.Same(access.Expression, guard.Receiver)
        || ctx.Model.GetSymbolInfo(target).Symbol is { } symbol && watched.Contains(symbol);

    private static string Advice(WalkContext ctx, LookupGuard guard, SyntaxNode site)
    {
        var tryGet = $"{guard.Receiver}.TryGetValue({guard.Item}, out var value)";
        return site switch
        {
            IfStatementSyntax when guard.Negated => $"Use `if (!{tryGet})` and then `value`.",
            IfStatementSyntax => $"Use `if ({tryGet})` and then `value`.",
            BinaryExpressionSyntax => $"Use `{tryGet} && ...` with `value`.",
            ConditionalExpressionSyntax { WhenTrue: ElementAccessExpressionSyntax, WhenFalse: var fallback }
                when LookupGuards.IsStable(fallback) && CanGetValueOrDefault(ctx, guard) =>
                $"Use `{guard.Receiver}.{GetValueOrDefaultMethod}({guard.Item}, {fallback})`.",
            _ => $"Use `{tryGet} ? ... : ...` with `value`.",
        };
    }

    private static bool CanGetValueOrDefault(WalkContext ctx, LookupGuard guard) =>
        ctx.Model.GetTypeInfo(guard.Receiver).Type is { } type
        && ctx.Model.LookupSymbols(guard.Call.SpanStart, type, GetValueOrDefaultMethod, includeReducedExtensionMethods: true)
            .OfType<IMethodSymbol>()
            .Any(method => method.Parameters.Length == GetValueOrDefaultArity);
}
