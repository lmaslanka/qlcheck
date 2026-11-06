// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Qlcheck.Languages.CSharp.Catalog;

// Rows about blocks, branches and switch sections (plan 12).
internal static class BranchPatterns
{
    private const int MinBranches = 3;

    // A bare `{ ... }` statement inside another block. An empty one is no-empty-block's.
    public static void NestedBlock(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.Block))
        {
            if (node is BlockSyntax { Parent: BlockSyntax, Statements.Count: > 0 })
            {
                ctx.Report(id, node);
            }
        }
    }

    // Two identical branches among three or more, in an if/else-if chain or a switch. As in Sonar's S1871, a branch of
    // one statement (plus a trailing `break`) is skipped unless every branch is the same. The then and else of one
    // `if` are identical-branches'.
    public static void IdenticalBranch(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.IfStatement))
        {
            if (node.Parent is not ElseClauseSyntax)
            {
                ReportRepeats(ctx, id, Chain((IfStatementSyntax)node));
            }
        }

        foreach (var node in ctx.Nodes(SyntaxKind.SwitchStatement))
        {
            var sections = ((SwitchStatementSyntax)node).Sections;
            ReportRepeats(ctx, id, sections.Select(section => new Branch(section, section.Statements, section)).ToList());
        }
    }

    // Like Sonar's S1862: a condition repeated in one if/else-if chain, whose later branch never runs.
    public static void IdenticalCondition(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.IfStatement))
        {
            if (node.Parent is ElseClauseSyntax)
            {
                continue;
            }

            var seen = new List<ExpressionSyntax>();
            for (var current = (IfStatementSyntax?)node; current is not null; current = current.Else?.Statement as IfStatementSyntax)
            {
                var earlier = seen.FirstOrDefault(condition => SyntaxFactory.AreEquivalent(condition, current.Condition));
                if (earlier is not null)
                {
                    var line = earlier.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                    ctx.Report(id, current.Condition, $"Line {line} tests it already.");
                }

                seen.Add(current.Condition);
            }
        }
    }

    // Like Sonar's S3532: a `default:` section of its own that holds only `break;`, with no comment saying why.
    public static void EmptyDefault(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.SwitchSection))
        {
            if (node is SwitchSectionSyntax { Labels: [DefaultSwitchLabelSyntax label], Statements: [BreakStatementSyntax] } section
                && !section.DescendantTrivia().Any(IsComment))
            {
                ctx.Report(id, label);
            }
        }
    }

    // Like Sonar's S3458: a `case` label in the same section as `default:`, which runs that section anyway.
    public static void FallthroughToDefault(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.SwitchSection))
        {
            var labels = ((SwitchSectionSyntax)node).Labels;
            if (labels.Any(label => label.IsKind(SyntaxKind.DefaultSwitchLabel)))
            {
                foreach (var label in labels.Where(label => !label.IsKind(SyntaxKind.DefaultSwitchLabel)))
                {
                    ctx.Report(id, label);
                }
            }
        }
    }

    private static List<Branch> Chain(IfStatementSyntax first)
    {
        var branches = new List<Branch>();
        for (var current = first; current is not null; current = current.Else?.Statement as IfStatementSyntax)
        {
            branches.Add(new Branch(current.Statement, Statements(current.Statement), current));
            if (current.Else is { Statement: not IfStatementSyntax } last)
            {
                branches.Add(new Branch(last.Statement, Statements(last.Statement), current));
            }
        }

        return branches;
    }

    private static void ReportRepeats(WalkContext ctx, string id, List<Branch> branches)
    {
        if (branches.Count < MinBranches)
        {
            return;
        }

        var allSame = branches.Skip(1).All(branch => Same(branch, branches[0]));
        for (var later = 1; later < branches.Count; later++)
        {
            var branch = branches[later];
            if (!allSame && Size(branch.Statements) <= 1)
            {
                continue;
            }

            var earlier = branches.Take(later).FirstOrDefault(other => other.Owner != branch.Owner && Same(other, branch));
            if (earlier is not null)
            {
                var line = earlier.Node.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                ctx.Report(id, branch.Node, $"It repeats the branch at line {line}.");
            }
        }
    }

    private static bool IsComment(SyntaxTrivia trivia) =>
        trivia.IsKind(SyntaxKind.SingleLineCommentTrivia) || trivia.IsKind(SyntaxKind.MultiLineCommentTrivia);

    private static IReadOnlyList<StatementSyntax> Statements(StatementSyntax statement) =>
        statement is BlockSyntax block ? block.Statements : [statement];

    private static int Size(IReadOnlyList<StatementSyntax> statements) =>
        statements.Count(statement => !statement.IsKind(SyntaxKind.BreakStatement));

    private static bool Same(Branch left, Branch right) =>
        left.Statements.Count == right.Statements.Count
        && left.Statements.Zip(right.Statements).All(pair => SyntaxFactory.AreEquivalent(pair.First, pair.Second));

    // One branch: the node reported, its statements, and the `if` or section that holds it.
    private sealed record Branch(SyntaxNode Node, IReadOnlyList<StatementSyntax> Statements, SyntaxNode Owner);
}
