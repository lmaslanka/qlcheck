// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Qlcheck.Languages.CSharp.Catalog;

// Commented-out code (plan 10): a comment block that parses as C# script without errors and has a
// `;`, `{` or `}`. A block is a run of `//` comments on consecutive lines at one column, or a single
// `/* */` comment, and gives one Finding at its first comment. Prose almost never parses.
internal static class CommentedCodePattern
{
    private const string LineMarker = "//";

    private const string BlockOpen = "/*";

    private const string BlockClose = "*/";

    private static readonly CSharpParseOptions ScriptOptions = new(LanguageVersion.Latest, kind: SourceCodeKind.Script);

    public static void Apply(WalkContext ctx, string id)
    {
        foreach (var block in Blocks(ctx.Tree.GetRoot()))
        {
            if (IsCode(string.Join('\n', block.Comments.Select(Text))))
            {
                ctx.Report(id, block.Comments[0].GetLocation());
            }
        }
    }

    private static List<CommentBlock> Blocks(SyntaxNode root)
    {
        var blocks = new List<CommentBlock>();
        foreach (var trivia in root.DescendantTrivia().Where(IsComment))
        {
            if (blocks.Count > 0 && blocks[^1].Accepts(trivia))
            {
                blocks[^1].Comments.Add(trivia);
                continue;
            }

            blocks.Add(new CommentBlock(trivia));
        }

        return blocks;
    }

    private static bool IsComment(SyntaxTrivia trivia) =>
        trivia.IsKind(SyntaxKind.SingleLineCommentTrivia) || trivia.IsKind(SyntaxKind.MultiLineCommentTrivia);

    private static string Text(SyntaxTrivia comment)
    {
        var text = comment.ToString();
        return comment.IsKind(SyntaxKind.MultiLineCommentTrivia)
            ? text[BlockOpen.Length..^BlockClose.Length]
            : text[LineMarker.Length..];
    }

    private static bool IsCode(string text)
    {
        var tree = CSharpSyntaxTree.ParseText(text, ScriptOptions);
        return !tree.GetDiagnostics().Any(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
            && tree.GetRoot().DescendantTokens().Any(IsPunctuation);
    }

    // A script's last expression needs no `;`; the parser adds a missing one, which does not count.
    private static bool IsPunctuation(SyntaxToken token) =>
        !token.IsMissing
        && (token.IsKind(SyntaxKind.SemicolonToken) || token.IsKind(SyntaxKind.OpenBraceToken) || token.IsKind(SyntaxKind.CloseBraceToken));

    private sealed class CommentBlock(SyntaxTrivia first)
    {
        public List<SyntaxTrivia> Comments { get; } = [first];

        // A `//` comment joins a run of `//` comments that ends on the line above, at the same column.
        public bool Accepts(SyntaxTrivia next) =>
            next.IsKind(SyntaxKind.SingleLineCommentTrivia)
            && Comments[^1].IsKind(SyntaxKind.SingleLineCommentTrivia)
            && Continues(Comments[^1], next);

        private static bool Continues(SyntaxTrivia previous, SyntaxTrivia next)
        {
            var before = previous.GetLocation().GetLineSpan().StartLinePosition;
            var after = next.GetLocation().GetLineSpan().StartLinePosition;
            return after.Line == before.Line + 1 && after.Character == before.Character;
        }
    }
}
