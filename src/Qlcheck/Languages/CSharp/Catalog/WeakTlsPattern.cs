// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// no-weak-tls (plan 30, D8): `SslProtocols.Ssl2`, `Ssl3`, `Tls`, `Tls11` or `Default` (`Ssl3 | Tls`), or
// `SecurityProtocolType.Ssl3`, `Tls` or `Tls11`, by symbol, where `SetValues.IsSet`. Test files and generated code are
// skipped (D1). Finding on the member access.
internal static class WeakTlsPattern
{
    private static readonly Dictionary<string, HashSet<string>> WeakMembers = new(StringComparer.Ordinal)
    {
        ["System.Security.Authentication.SslProtocols"] = new(StringComparer.Ordinal) { "Ssl2", "Ssl3", "Tls", "Tls11", "Default" },
        ["System.Net.SecurityProtocolType"] = new(StringComparer.Ordinal) { "Ssl3", "Tls", "Tls11" },
    };

    public static void Apply(WalkContext ctx, string id)
    {
        if (SecurityFiles.IsSkipped(ctx))
        {
            return;
        }

        foreach (var access in ctx.Nodes(SyntaxKind.SimpleMemberAccessExpression).OfType<MemberAccessExpressionSyntax>())
        {
            if (ctx.Model.GetSymbolInfo(access).Symbol is IFieldSymbol { ContainingType: var type } field
                && WeakMembers.TryGetValue(Symbols.QualifiedName(type), out var weak)
                && weak.Contains(field.Name)
                && SetValues.IsSet(access))
            {
                ctx.Report(id, access);
            }
        }
    }
}
