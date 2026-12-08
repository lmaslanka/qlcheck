// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Qlcheck.Languages.CSharp.Catalog;

// regular-number-pattern (plan 24b, Syntax): a decimal literal with `_` in its integer part whose groups are not 1-3
// digits followed by groups of exactly 3 (`1_00_000`, `1_0000`, `1000_000` (D9), `1__000`). The fraction, exponent and
// suffix are left as written; hex and binary literals are skipped. Generated files are skipped. Finding on the
// literal; replacement the integer part regrouped in threes.
internal static class RegularNumberPattern
{
    private const char Separator = '_';

    private const int GroupSize = 3;

    private const string HexPrefix = "0x";

    private const string BinaryPrefix = "0b";

    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var token in ctx.Tree.GetRoot().DescendantTokens())
        {
            if (token.IsKind(SyntaxKind.NumericLiteralToken) && token.Parent is { } literal && Regrouped(token.Text) is { } replacement)
            {
                ctx.ReportWith(id, literal, replacement);
            }
        }
    }

    // The literal with its integer part regrouped, or null when it is regular or not a decimal literal.
    private static string? Regrouped(string text)
    {
        if (text.StartsWith(HexPrefix, StringComparison.OrdinalIgnoreCase) || text.StartsWith(BinaryPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var length = 0;
        while (length < text.Length && (char.IsAsciiDigit(text[length]) || text[length] == Separator))
        {
            length++;
        }

        var integer = text[..length];
        if (!integer.Contains(Separator) || IsRegular(integer))
        {
            return null;
        }

        return $"{InThrees(integer.Replace(Separator.ToString(), string.Empty, StringComparison.Ordinal))}{text[length..]}";
    }

    private static bool IsRegular(string integer)
    {
        var groups = integer.Split(Separator);
        return groups[0].Length is >= 1 and <= GroupSize && groups.Skip(1).All(group => group.Length == GroupSize);
    }

    private static string InThrees(string digits)
    {
        // The first group takes what is left over: 1 to 3 digits.
        var head = ((digits.Length - 1) % GroupSize) + 1;
        var groups = new List<string> { digits[..head] };
        for (var start = head; start < digits.Length; start += GroupSize)
        {
            groups.Add(digits.Substring(start, GroupSize));
        }

        return string.Join(Separator, groups);
    }
}
