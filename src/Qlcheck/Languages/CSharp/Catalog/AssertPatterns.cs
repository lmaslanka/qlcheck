// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// Rows about test assertions and Debug/Trace asserts (plan 13 split them out of SymbolPatterns).
internal static class AssertPatterns
{
    private const string TrueMethodName = "True";

    private const string AssertTypeName = "Assert";

    public static void NoBooleanLiteralAssert(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.InvocationExpression))
        {
            if (node is not InvocationExpressionSyntax invocation
                || !Symbols.IsCallNamed(ctx, invocation, TrueMethodName, type => type.Name == AssertTypeName)
                || invocation.ArgumentList.Arguments.Count == 0)
            {
                continue;
            }

            var argument = invocation.ArgumentList.Arguments[0].Expression;
            if (argument.IsKind(SyntaxKind.TrueLiteralExpression) || argument.IsKind(SyntaxKind.FalseLiteralExpression))
            {
                ctx.Report(id, invocation);
            }
        }
    }

    private const string AreEqualMethodName = "AreEqual";

    private const int ExpectedArgumentCount = 2;

    public static void AssertArgumentOrder(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.InvocationExpression))
        {
            if (node is not InvocationExpressionSyntax invocation
                || !Symbols.IsCallNamed(ctx, invocation, AreEqualMethodName, type => type.Name == AssertTypeName)
                || invocation.ArgumentList.Arguments.Count < ExpectedArgumentCount)
            {
                continue;
            }

            var first = invocation.ArgumentList.Arguments[0].Expression;
            var second = invocation.ArgumentList.Arguments[1].Expression;
            if (first is not LiteralExpressionSyntax && second is LiteralExpressionSyntax)
            {
                ctx.Report(id, invocation);
            }
        }
    }

    private const string AssertMethodName = "Assert";

    private const string DebugTypeName = "Debug";

    private const string TraceTypeName = "Trace";

    public static void AssertNoSideEffect(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.InvocationExpression))
        {
            if (node is not InvocationExpressionSyntax invocation
                || !Symbols.IsCallNamed(ctx, invocation, AssertMethodName, type => type.Name is DebugTypeName or TraceTypeName)
                || invocation.ArgumentList.Arguments.Count == 0)
            {
                continue;
            }

            if (HasSideEffect(invocation.ArgumentList.Arguments[0].Expression))
            {
                ctx.Report(id, invocation);
            }
        }
    }

    private static bool HasSideEffect(SyntaxNode node) =>
        node.DescendantNodesAndSelf().Any(descendant =>
            descendant is InvocationExpressionSyntax
                or AssignmentExpressionSyntax
                or PostfixUnaryExpressionSyntax
                or PrefixUnaryExpressionSyntax
                or ObjectCreationExpressionSyntax);

    private const int MessageOnlyArgumentCount = 1;

    public static void CompleteAssertion(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.InvocationExpression))
        {
            if (node is InvocationExpressionSyntax invocation
                && Symbols.IsCallNamed(ctx, invocation, AssertMethodName, type => type.Name is DebugTypeName or TraceTypeName)
                && invocation.ArgumentList.Arguments.Count == MessageOnlyArgumentCount)
            {
                ctx.Report(id, invocation);
            }
        }
    }

}
