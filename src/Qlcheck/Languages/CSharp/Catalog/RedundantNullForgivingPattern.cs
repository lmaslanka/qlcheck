// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Qlcheck.Languages.CSharp.Catalog;

// redundant-null-forgiving (plan 19, revived from the plan 01 backlog): a `!` in a nullable-enabled context whose
// operand's flow state is already NotNull, so it suppresses nothing: `s!` after `string s = "x"`, `new Foo()!`,
// `this!`. `null!` and `default!` are never reported. A `!` in a nullable-disabled context is out of scope (D4). A
// file with compile errors gives nothing (ADR 0003). Finding on `x!`, with `x` as replacement. Test files are
// included (D7).
// The semantic model gives an operand of `!` the state after the `!` (always NotNull), so each `!` is judged on a
// copy of the file with only that `!` removed: the operand must be NotNull there, and the enclosing member must get no
// warning it did not have. The second rule catches nested nullability mismatches (`List<string> strict = loose!` for a
// `List<string?>`) and later uses that relied on the `!`. Removing every `!` at once would not do: after warning on
// one, the compiler treats the value as not null, which hides that the next `!` is needed.
internal static class RedundantNullForgivingPattern
{
    public static void Apply(WalkContext ctx, string id)
    {
        var candidates = ctx.Nodes(SyntaxKind.SuppressNullableWarningExpression)
            .Cast<PostfixUnaryExpressionSyntax>()
            .Where(suppression => IsCandidate(ctx.Model, suppression))
            .ToList();
        if (candidates.Count == 0 || ctx.Model.GetDiagnostics().Any(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error))
        {
            return;
        }

        foreach (var suppression in candidates.Where(suppression => IsRedundant(ctx, suppression)))
        {
            ctx.ReportWith(id, suppression, suppression.Operand.ToString());
        }
    }

    // A `!` in a nullable-enabled context, on an operand other than `null` or `default`.
    private static bool IsCandidate(SemanticModel model, PostfixUnaryExpressionSyntax suppression)
    {
        var context = model.GetNullableContext(suppression.SpanStart);
        return context.AnnotationsEnabled()
            && context.WarningsEnabled()
            && !suppression.Operand.IsKind(SyntaxKind.NullLiteralExpression)
            && !suppression.Operand.IsKind(SyntaxKind.DefaultLiteralExpression)
            && suppression.Operand is not DefaultExpressionSyntax;
    }

    private static bool IsRedundant(WalkContext ctx, PostfixUnaryExpressionSyntax suppression)
    {
        var mark = new SyntaxAnnotation();
        var root = ctx.Tree.GetRoot().ReplaceNode(suppression, suppression.Operand.WithTriviaFrom(suppression).WithAdditionalAnnotations(mark));
        var tree = ctx.Tree.WithRootAndOptions(root, ctx.Tree.Options);
        var model = ctx.Model.Compilation.ReplaceSyntaxTree(ctx.Tree, tree).GetSemanticModel(tree);
        var operand = tree.GetRoot().GetAnnotatedNodes(mark).Single();
        return model.GetTypeInfo(operand).Nullability.FlowState == NullableFlowState.NotNull
            && !HasNewWarning(Warnings(ctx.Model, Scope(suppression)), Warnings(model, Scope(operand)));
    }

    // The member whose flow analysis the `!` takes part in; the whole file for top-level statements.
    private static SyntaxNode Scope(SyntaxNode node) =>
        node.Ancestors().FirstOrDefault(ancestor => ancestor is MemberDeclarationSyntax and not BaseTypeDeclarationSyntax and not BaseNamespaceDeclarationSyntax and not GlobalStatementSyntax)
        ?? node.SyntaxTree.GetRoot();

    private static Dictionary<string, int> Warnings(SemanticModel model, SyntaxNode scope) =>
        model.GetDiagnostics(scope.Span)
            .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Warning)
            .GroupBy(diagnostic => diagnostic.Id, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);

    private static bool HasNewWarning(Dictionary<string, int> before, Dictionary<string, int> after) =>
        after.Any(warning => warning.Value > before.GetValueOrDefault(warning.Key));
}
