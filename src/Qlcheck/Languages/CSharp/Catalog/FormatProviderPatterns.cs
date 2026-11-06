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

    private const string ToStringName = "ToString";

    private static readonly HashSet<string> DateTypes = new(StringComparer.Ordinal)
    {
        "System.DateTime", "System.DateTimeOffset", "System.TimeSpan", "System.DateOnly", "System.TimeOnly",
    };

    private static readonly HashSet<string> FormattedDateTypes = new(StringComparer.Ordinal)
    {
        "System.DateTime", "System.DateTimeOffset", "System.DateOnly", "System.TimeOnly",
    };

    // Types whose `ToString(IFormatProvider)` ignores the provider.
    private static readonly HashSet<string> CultureFreeTypes = new(StringComparer.Ordinal)
    {
        "System.String", "System.Char", "System.Boolean", "System.Guid", "System.Enum",
    };

    private const string FormattableName = "System.IFormattable";

    private static readonly HashSet<string> ParseMethods = new(StringComparer.Ordinal) { "Parse", "TryParse", "ParseExact", "TryParseExact" };

    // A date or time `Parse` or `TryParse` overload with no IFormatProvider, so the text is read in the current
    // culture of whatever machine runs it.
    public static void ParseProvider(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.InvocationExpression))
        {
            if (ctx.Model.GetSymbolInfo(node).Symbol is IMethodSymbol method && IsDateParse(method) && !method.Parameters.Any(IsProvider))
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
            if (HardcodedDateFormat(ctx, node) is { } format)
            {
                ctx.Report(id, format, "Use a standard format such as `\"d\"` or `\"g\"`, or pass the culture the format is meant for.");
            }
        }
    }

    private static LiteralExpressionSyntax? HardcodedDateFormat(WalkContext ctx, SyntaxNode node) =>
        node is InvocationExpressionSyntax { ArgumentList.Arguments: [{ Expression: LiteralExpressionSyntax { RawKind: (int)SyntaxKind.StringLiteralExpression } format }] }
        && format.Token.ValueText.Length > 1
        && ctx.Model.GetSymbolInfo(node).Symbol is IMethodSymbol { Name: ToStringName } method
        && FormattedDateTypes.Contains(Symbols.QualifiedName(method.ContainingType))
            ? format
            : null;

    // Like CA1305: a call whose method has an overload that is the same apart from one more IFormatProvider parameter,
    // so the result depends on the machine's culture. Date and time parsing is format-provider-on-parse's, and a custom
    // date format no-hardcoded-date-format's.
    public static void PreferProvider(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.InvocationExpression))
        {
            if (ctx.Model.GetSymbolInfo(node).Symbol is IMethodSymbol method
                && CouldTakeProvider(method)
                && !ProviderIsMoot(ctx, node, method)
                && InterpolationNeedsCulture(ctx, (InvocationExpressionSyntax)node))
            {
                ctx.Report(id, node, "Pass `CultureInfo.InvariantCulture` for text machines read, or `CultureInfo.CurrentCulture` for text people read.");
            }
        }
    }

    private static bool CouldTakeProvider(IMethodSymbol method) => !method.Parameters.Any(IsProvider) && HasProviderOverload(method);

    // Calls whose provider changes nothing, or that another row reports.
    private static bool ProviderIsMoot(WalkContext ctx, SyntaxNode node, IMethodSymbol method) =>
        IsCultureFreeToString(method) || IsDateParse(method) || HardcodedDateFormat(ctx, node) is not null;

    private static bool IsCultureFreeToString(IMethodSymbol method) =>
        method.Name == ToStringName && CultureFreeTypes.Contains(Symbols.QualifiedName(method.ContainingType));

    private static bool IsDateParse(IMethodSymbol method) =>
        ParseMethods.Contains(method.Name) && DateTypes.Contains(Symbols.QualifiedName(method.ContainingType));

    // An interpolated string argument needs a culture only when a hole holds a formattable value, such as a number.
    private static bool InterpolationNeedsCulture(WalkContext ctx, InvocationExpressionSyntax invocation)
    {
        var interpolations = invocation.ArgumentList.Arguments.Select(argument => argument.Expression).OfType<InterpolatedStringExpressionSyntax>().ToList();
        return interpolations.Count == 0
            || interpolations.SelectMany(text => text.Contents.OfType<InterpolationSyntax>())
                .Any(hole => ctx.Model.GetTypeInfo(hole.Expression).Type is { } type
                    && Symbols.Is(type, FormattableName)
                    && type.TypeKind != TypeKind.Enum
                    && !CultureFreeTypes.Contains(Symbols.QualifiedName(type)));
    }

    private static bool IsProvider(IParameterSymbol parameter) => Symbols.QualifiedName(parameter.Type) == FormatProviderName;

    private static bool HasProviderOverload(IMethodSymbol method) =>
        method.ContainingType.GetMembers(method.Name).OfType<IMethodSymbol>().Any(overload =>
            overload.IsStatic == method.IsStatic
            && overload.DeclaredAccessibility == Accessibility.Public
            && overload.Parameters.Length == method.Parameters.Length + 1
            && overload.Parameters.Count(IsProvider) == 1
            && overload.Parameters.Where(parameter => !IsProvider(parameter))
                .Zip(method.OriginalDefinition.Parameters)
                .All(pair => pair.First.RefKind == pair.Second.RefKind && SymbolEqualityComparer.Default.Equals(pair.First.Type, pair.Second.Type)));
}
