// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// The shape `no-weak-hash` and `robust-cipher` share (plans 15, 34): a factory call or a `new` of a weak algorithm
// type, and CryptoConfig-style creation from a constant algorithm name. Each Finding carries `message`, the row's
// wording for this project's targets (plan 40).
internal static class CryptoFactories
{
    public static void Report(
        WalkContext ctx,
        string id,
        string message,
        Func<InvocationExpressionSyntax, bool> isWeakCall,
        Func<ITypeSymbol?, bool> isWeakType)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.InvocationExpression))
        {
            if (isWeakCall((InvocationExpressionSyntax)node))
            {
                ctx.ReportCustom(id, node, message);
            }
        }

        foreach (var node in ctx.Nodes(SyntaxKind.ObjectCreationExpression).Concat(ctx.Nodes(SyntaxKind.ImplicitObjectCreationExpression)))
        {
            if (isWeakType(Symbols.TypeOf(ctx, node)))
            {
                ctx.ReportCustom(id, node, message);
            }
        }
    }

    // The first argument is a constant string in `names` (an algorithm name CryptoConfig maps).
    public static bool NamesOneOf(WalkContext ctx, InvocationExpressionSyntax invocation, IReadOnlySet<string> names) =>
        invocation.ArgumentList.Arguments.FirstOrDefault() is { } argument
        && ctx.Model.GetConstantValue(argument.Expression) is { HasValue: true, Value: string name }
        && names.Contains(name);
}
