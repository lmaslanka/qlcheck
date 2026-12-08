// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// no-duplicate-cast (plan 24b, D12): `(T)E` where the stable expression `E` was already tested for the same `T`: in
// the then-branch of `if (E is T ...)`, the right side of `E is T && ...`, the true arm of `E is T ? ... : ...` (the
// test may be any `&&` conjunct of the condition), or after `var y = E as T;` earlier in an enclosing block. `E` is
// the same by `LookupGuards.Same` and not written between the test and the cast. `E is T t` and the early-return
// form are not judged. Generated files are skipped. Finding on the cast; no replacement.
internal static class DuplicateCastPattern
{
    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var node in ctx.Nodes(SyntaxKind.CastExpression))
        {
            var cast = (CastExpressionSyntax)node;
            if (LookupGuards.IsStable(cast.Expression)
                && ctx.Model.GetTypeInfo(cast.Type).Type is { } type
                && Tests(cast).Any(test => Repeats(ctx.Model, test, cast, type)))
            {
                ctx.Report(id, cast);
            }
        }
    }

    // The earlier expressions that may have tested the cast's operand: the conjuncts of each condition that guards it,
    // and the `as` initializers before it in its blocks.
    private static IEnumerable<ExpressionSyntax> Tests(CastExpressionSyntax cast)
    {
        SyntaxNode child = cast;
        foreach (var ancestor in cast.Ancestors())
        {
            var guards = ancestor switch
            {
                IfStatementSyntax statement when statement.Statement == child => Conjuncts(statement.Condition),
                BinaryExpressionSyntax { RawKind: (int)SyntaxKind.LogicalAndExpression } conjunction when conjunction.Right == child => Conjuncts(conjunction.Left),
                ConditionalExpressionSyntax conditional when conditional.WhenTrue == child => Conjuncts(conditional.Condition),
                BlockSyntax block => AsBefore(block, child),
                _ => [],
            };
            foreach (var guard in guards)
            {
                yield return guard;
            }

            child = ancestor;
        }
    }

    private static IEnumerable<ExpressionSyntax> Conjuncts(ExpressionSyntax condition) =>
        Shapes.Unwrapped(condition) is BinaryExpressionSyntax { RawKind: (int)SyntaxKind.LogicalAndExpression } conjunction
            ? Conjuncts(conjunction.Left).Concat(Conjuncts(conjunction.Right))
            : [Shapes.Unwrapped(condition)];

    // The `as` initializers of the block's statements before the one holding the cast.
    private static IEnumerable<ExpressionSyntax> AsBefore(BlockSyntax block, SyntaxNode child) =>
        block.Statements
            .TakeWhile(statement => statement != child)
            .OfType<LocalDeclarationStatementSyntax>()
            .SelectMany(local => local.Declaration.Variables)
            .Select(variable => variable.Initializer?.Value)
            .OfType<BinaryExpressionSyntax>()
            .Where(value => value.IsKind(SyntaxKind.AsExpression));

    // `E is T` or `E as T` for the cast's `E` and `T`, with no write to `E` in between.
    private static bool Repeats(SemanticModel model, ExpressionSyntax test, CastExpressionSyntax cast, ITypeSymbol type) =>
        test is BinaryExpressionSyntax { RawKind: (int)SyntaxKind.IsExpression or (int)SyntaxKind.AsExpression } binary
        && LookupGuards.Same(binary.Left, cast.Expression)
        && SymbolEqualityComparer.Default.Equals(model.GetTypeInfo(binary.Right).Type, type)
        && !(model.GetSymbolInfo(Shapes.Unwrapped(cast.Expression)).Symbol is { } operand && LocalFacts.WrittenBetween(model, operand, binary, cast));
}
