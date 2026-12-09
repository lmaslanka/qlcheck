// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// no-weak-tls (plan 30, D8): `SslProtocols.Ssl2`, `Ssl3`, `Tls`, `Tls11` or `Default` (`Ssl3 | Tls`), or
// `SecurityProtocolType.Ssl3`, `Tls` or `Tls11`, by symbol, where `SetValues.IsSet`. Test files and generated code are
// skipped (D1). Finding on the member access. The advice names `SecurityProtocolType.SystemDefault` and
// `SslProtocols.Tls13` only where every target has them (plan 40, D5).
internal static class WeakTlsPattern
{
    private const string Premise = "Do not enable SSL 2.0, SSL 3.0, TLS 1.0 or TLS 1.1: they have known attacks, and current servers refuse them. Let the operating system choose (`SslProtocols.None`";

    private const string SystemDefaultAdvice = ", `SecurityProtocolType.SystemDefault`";

    private const string Tls12Advice = "), or allow only `SslProtocols.Tls12";

    private const string Tls13Advice = " | SslProtocols.Tls13";

    // .NET Core 2.0, .NET Standard 2.1 and .NET Framework 4.7.
    private const string SystemDefaultApi = "F:System.Net.SecurityProtocolType.SystemDefault";

    // .NET Core 3.0 and .NET Framework 4.8, never .NET Standard.
    private const string Tls13Api = "F:System.Security.Authentication.SslProtocols.Tls13";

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

        var systemDefault = TargetFrameworks.Allow(ctx, SystemDefaultApi);
        var tls13 = TargetFrameworks.Allow(ctx, Tls13Api);
        var message = systemDefault && tls13 ? ctx.Message(id) : Compose(systemDefault, tls13);
        foreach (var access in ctx.Nodes(SyntaxKind.SimpleMemberAccessExpression).OfType<MemberAccessExpressionSyntax>())
        {
            if (ctx.Model.GetSymbolInfo(access).Symbol is IFieldSymbol { ContainingType: var type } field
                && WeakMembers.TryGetValue(Symbols.QualifiedName(type), out var weak)
                && weak.Contains(field.Name)
                && SetValues.IsSet(access))
            {
                ctx.ReportCustom(id, access, message);
            }
        }
    }

    // With both APIs it is the json message.
    internal static string Compose(bool systemDefault, bool tls13) =>
        $"{Premise}{(systemDefault ? SystemDefaultAdvice : string.Empty)}{Tls12Advice}{(tls13 ? Tls13Advice : string.Empty)}`.";
}
