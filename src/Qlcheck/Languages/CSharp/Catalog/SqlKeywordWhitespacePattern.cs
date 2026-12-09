// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Qlcheck.Languages.CSharp.Catalog;

// sql-keyword-whitespace (plan 29, D7, D10): in the outermost `+` chain whose literal text `SqlText.LooksLikeSql`, two
// adjacent pieces whose touching ends are both word characters, when one of the two touching words is a SQL keyword
// (`SqlText.IsKeyword`). A non-literal piece, or an interpolation hole at the edge of an interpolated string, counts as
// a word that is not a keyword. One Finding per junction, on the right-hand piece; when that piece is a regular string
// literal, the replacement is the same literal with a leading space.
internal static class SqlKeywordWhitespacePattern
{
    private const string NotAKeyword = "";

    private const char Quote = '"';

    public static void Apply(WalkContext ctx, string id)
    {
        foreach (var binary in ctx.Nodes(SyntaxKind.AddExpression).OfType<BinaryExpressionSyntax>())
        {
            if (binary.Parent.IsKind(SyntaxKind.AddExpression))
            {
                continue;
            }

            var pieces = new List<ExpressionSyntax>();
            Flatten(binary, pieces);
            if (!SqlText.LooksLikeSql(string.Join(' ', pieces.Select(Text))))
            {
                continue;
            }

            for (var index = 1; index < pieces.Count; index++)
            {
                if (Glued(pieces[index - 1], pieces[index]))
                {
                    ctx.ReportWith(id, pieces[index], Spaced(pieces[index]));
                }
            }
        }
    }

    private static void Flatten(ExpressionSyntax expression, List<ExpressionSyntax> pieces)
    {
        if (expression is BinaryExpressionSyntax binary && binary.IsKind(SyntaxKind.AddExpression))
        {
            Flatten(binary.Left, pieces);
            Flatten(binary.Right, pieces);
            return;
        }

        pieces.Add(expression);
    }

    // The literal text of a piece: a string literal's value, an interpolated string's text parts; nothing otherwise.
    private static string Text(ExpressionSyntax piece) =>
        piece switch
        {
            LiteralExpressionSyntax literal when literal.IsKind(SyntaxKind.StringLiteralExpression) => literal.Token.ValueText,
            InterpolatedStringExpressionSyntax interpolated => string.Join(' ', interpolated.Contents.OfType<InterpolatedStringTextSyntax>().Select(text => text.TextToken.ValueText)),
            _ => string.Empty,
        };

    private static bool Glued(ExpressionSyntax left, ExpressionSyntax right) =>
        Edge(left, atEnd: true) is { } before
        && Edge(right, atEnd: false) is { } after
        && (SqlText.IsKeyword(before) || SqlText.IsKeyword(after));

    // The word touching the junction at one end of a piece: null when that end is not a word character, `NotAKeyword`
    // for a value or an interpolation hole.
    private static string? Edge(ExpressionSyntax piece, bool atEnd)
    {
        switch (piece)
        {
            case LiteralExpressionSyntax literal when literal.IsKind(SyntaxKind.StringLiteralExpression):
                return Word(literal.Token.ValueText, atEnd);
            case InterpolatedStringExpressionSyntax interpolated:
                var content = atEnd ? interpolated.Contents.LastOrDefault() : interpolated.Contents.FirstOrDefault();
                return content switch
                {
                    InterpolatedStringTextSyntax text => Word(text.TextToken.ValueText, atEnd),
                    InterpolationSyntax => NotAKeyword,
                    _ => null,
                };
            default:
                return NotAKeyword;
        }
    }

    private static string? Word(string text, bool atEnd)
    {
        var length = 0;
        while (length < text.Length && IsWordChar(text[atEnd ? text.Length - 1 - length : length]))
        {
            length++;
        }

        if (length == 0)
        {
            return null;
        }

        return atEnd ? text[^length..] : text[..length];
    }

    private static bool IsWordChar(char character) => char.IsLetterOrDigit(character) || character == '_';

    // The right-hand piece with a leading space, when it is a regular (not verbatim or raw) string literal.
    private static string? Spaced(ExpressionSyntax piece) =>
        piece is LiteralExpressionSyntax { Token.Text: [Quote, not Quote, ..] text } && piece.IsKind(SyntaxKind.StringLiteralExpression)
            ? $"{Quote} {text[1..]}"
            : null;
}
