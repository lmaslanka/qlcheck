// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// timezone-id-direct (plan 24a): a call to a `TimeZoneConverter.TZConvert` member that the BCL covers since .NET 6
// (`FindSystemTimeZoneById` takes IANA and Windows ids; `TryConvert...Id` converts them), by symbol. Only where every
// target is .NET 6+ (D4) and the project is not globalization-invariant, where the BCL cannot convert ids (D17).
// Generated files are skipped. Finding on the call.
internal static class TimeZoneConverterPattern
{
    private const string ConverterType = "TimeZoneConverter.TZConvert";

    private const string InvariantGlobalization = "InvariantGlobalization";

    // The BCL's IANA conversion, .NET 6 (plan 40).
    private const string IanaConversionApi = "M:System.TimeZoneInfo.TryConvertIanaIdToWindowsId(System.String,System.String@)~System.Boolean";

    private static readonly HashSet<string> Covered = new(StringComparer.Ordinal)
    {
        "GetTimeZoneInfo", "TryGetTimeZoneInfo", "IanaToWindows", "WindowsToIana", "TryIanaToWindows", "TryWindowsToIana",
    };

    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text)
            || !TargetFrameworks.Allow(ctx, IanaConversionApi)
            || ctx.Project.IsTrue(InvariantGlobalization))
        {
            return;
        }

        foreach (var node in ctx.Nodes(SyntaxKind.InvocationExpression))
        {
            if (Symbols.SymbolOf(ctx, node) is IMethodSymbol { ContainingType: { } type } method
                && Covered.Contains(method.Name)
                && Symbols.QualifiedName(type) == ConverterType)
            {
                ctx.Report(id, node);
            }
        }
    }
}
