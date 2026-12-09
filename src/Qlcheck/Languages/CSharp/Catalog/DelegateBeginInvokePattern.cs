// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Qlcheck.Languages.CSharp.Catalog;

// no-delegate-begin-invoke (plan 31, D1, D2): a call to `BeginInvoke` declared on a delegate type, which throws
// `PlatformNotSupportedException` on .NET Core and .NET 5+, with or without an `EndInvoke`. `Control.BeginInvoke`,
// `Dispatcher.BeginInvoke` and extension methods are methods of classes and never match. A project whose every
// target is .NET Framework, where the call works, is skipped; a loose file or a `netstandard` target is reported.
// Finding on the invocation.
internal static class DelegateBeginInvokePattern
{
    private const string BeginInvoke = "BeginInvoke";

    public static void Apply(WalkContext ctx, string id)
    {
        if (TargetsOnlyNetFramework(ctx.TargetFrameworks))
        {
            return;
        }

        foreach (var invocation in ctx.Nodes(SyntaxKind.InvocationExpression).OfType<InvocationExpressionSyntax>())
        {
            if (ctx.Model.GetSymbolInfo(invocation).Symbol is IMethodSymbol { Name: BeginInvoke, ContainingType.TypeKind: TypeKind.Delegate })
            {
                ctx.Report(id, invocation);
            }
        }
    }

    private static bool TargetsOnlyNetFramework(IReadOnlyList<string> targets) =>
        targets.Count > 0 && targets.All(tfm => TargetFramework.Parse(tfm) is { Family: FrameworkFamily.NetFramework });
}
