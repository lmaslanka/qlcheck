// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Qlcheck.Languages.CSharp.Catalog.Queries;

internal static class FileFacts
{
    private const int EmptyCommentLimit = 4;

    private const char Newline = '\n';

    private const char Tab = '\t';

    public static bool MissingNewline(string text) => text.Length == 0 || text[^1] != Newline;

    public static bool HasTab(string text) => text.Contains(Tab);

    public static bool IsEmptyComment(SyntaxTrivia trivia)
    {
        if (!trivia.IsKind(SyntaxKind.SingleLineCommentTrivia) && !trivia.IsKind(SyntaxKind.MultiLineCommentTrivia))
        {
            return false;
        }

        var text = trivia.ToString().Trim();
        return text.Length <= EmptyCommentLimit && !text.Contains(' ', StringComparison.Ordinal);
    }
}
