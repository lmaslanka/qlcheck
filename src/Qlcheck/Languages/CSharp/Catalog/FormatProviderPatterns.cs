// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// Rows about culture-sensitive formatting and parsing (plan 12).
internal static class FormatProviderPatterns
{
    private const string FormatProviderName = "System.IFormatProvider";

    private static readonly HashSet<string> DateTypes = new(StringComparer.Ordinal)
    {
        "System.DateTime", "System.DateTimeOffset", "System.TimeSpan", "System.DateOnly", "System.TimeOnly",
    };

    private static readonly HashSet<string> FormattedDateTypes = new(StringComparer.Ordinal)
    {
        "System.DateTime", "System.DateTimeOffset", "System.DateOnly", "System.TimeOnly",
    };

    private static readonly HashSet<string> ParseMethods = new(StringComparer.Ordinal) { "Parse", "TryParse", "ParseExact", "TryParseExact" };

    // A date or time `Parse` or `TryParse` overload with no IFormatProvider, so the text is read in the current
    // culture of whatever machine runs it.
    public static void ParseProvider(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.InvocationExpression))
        {
            if (ctx.Model.GetSymbolInfo(node).Symbol is IMethodSymbol method
                && ParseMethods.Contains(method.Name)
                && DateTypes.Contains(Symbols.QualifiedName(method.ContainingType))
                && !method.Parameters.Any(parameter => Symbols.QualifiedName(parameter.Type) == FormatProviderName))
            {
                ctx.Report(id, node, "Pass `CultureInfo.InvariantCulture`, or the culture the text is written in.");
            }
        }
    }

    // Like Sonar's S6585: a date or time `ToString` with a custom format literal and no IFormatProvider, so users of
    // every culture see one culture's layout. A one-letter standard format (`"d"`, `"o"`) follows the culture; with a
    // provider the format is chosen for that culture, often an invariant one for machines.
    public static void HardcodedDateFormat(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.InvocationExpression))
        {
            if (node is InvocationExpressionSyntax { ArgumentList.Arguments: [{ Expression: LiteralExpressionSyntax { RawKind: (int)SyntaxKind.StringLiteralExpression } format }] }
                && format.Token.ValueText.Length > 1
                && ctx.Model.GetSymbolInfo(node).Symbol is IMethodSymbol { Name: "ToString" } method
                && FormattedDateTypes.Contains(Symbols.QualifiedName(method.ContainingType)))
            {
                ctx.Report(id, format, "Use a standard format such as `\"d\"` or `\"g\"`, or pass the culture the format is meant for.");
            }
        }
    }
}
