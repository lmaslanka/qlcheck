// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// null-forgiving-needs-nullable (plan 21, revived from the plan 01 backlog): a `!` where nullable warnings are off,
// so it has no warning to silence: `#nullable disable`, a project without `<Nullable>`, or annotations-only code (D1).
// `null!` and `default!` are included (D4). Skipped: generated code (D2), and a `!` in a member that holds a `#nullable`
// directive, where the `!` can change a warning in the part where warnings are on. Test files are included (D5). The
// context comes from directives and project options, so a file with compile errors is still judged. Finding on `x!`,
// with `x` as replacement (D3). A `!` where warnings are on belongs to redundant-null-forgiving. Below C# 8 nullable
// cannot be turned on, so the message drops that advice and says the `!` does not compile (plan 36).
internal static class NullForgivingNeedsNullablePattern
{
    // The message where nullable reference types (C# 8) do not compile; {0} is the project's oldest C# version.
    private const string BeforeCSharp8Message = "This `!` does nothing: nullable warnings are off here, so there is no warning for it to silence. Remove it. C# {0} has no nullable reference types, so the `!` does not compile here.";

    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        var message = CSharpFeatures.Allow(ctx, CSharpFeatures.NullableReferenceTypes)
            ? ctx.Message(id)
            : string.Format(System.Globalization.CultureInfo.InvariantCulture, BeforeCSharp8Message, ctx.Project.LanguageVersion.ToDisplayString());

        foreach (var node in ctx.Nodes(SyntaxKind.SuppressNullableWarningExpression))
        {
            var suppression = (PostfixUnaryExpressionSyntax)node;
            if (!ctx.Model.GetNullableContext(suppression.SpanStart).WarningsEnabled() && !SwitchesContext(Scope(suppression)))
            {
                ctx.ReportCustom(id, suppression, message, suppression.Operand.ToString());
            }
        }
    }

    // The member whose flow analysis the `!` takes part in; the whole file for top-level statements.
    private static SyntaxNode Scope(SyntaxNode node) =>
        node.Ancestors().FirstOrDefault(ancestor => ancestor is MemberDeclarationSyntax and not BaseTypeDeclarationSyntax and not BaseNamespaceDeclarationSyntax and not GlobalStatementSyntax)
        ?? node.SyntaxTree.GetRoot();

    // A `#nullable` directive inside the scope's span; one in the leading trivia, before the scope starts, does not count.
    private static bool SwitchesContext(SyntaxNode scope) =>
        scope.DescendantTrivia().Any(trivia => trivia.IsKind(SyntaxKind.NullableDirectiveTrivia) && scope.Span.Contains(trivia.SpanStart) && trivia.SpanStart > scope.SpanStart);
}
