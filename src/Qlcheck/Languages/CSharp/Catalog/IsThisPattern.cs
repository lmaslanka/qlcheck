// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Qlcheck.Languages.CSharp.Catalog;

// no-is-this (plan 23): a type test on `this` for a class deriving from the containing type: `is` (type, negated,
// declaration, recursive and `or`/`and` patterns), `as`, and a `switch` statement or expression on `this` (D7).
// Skipped: interfaces, the type itself or a base, type parameters, and a subtype nested inside the containing type,
// the closed-hierarchy idiom (D8). Generated files are skipped. Finding on the `is`/`as` expression, or on the
// switch's `this` (one per switch).
internal static class IsThisPattern
{
    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var node in ctx.Nodes(SyntaxKind.ThisExpression))
        {
            if (Test(node) is var (reported, tested) && ctx.Model.GetTypeInfo(node).Type is INamedTypeSymbol self
                && TestedTypes(ctx.Model, tested).Any(type => IsOutsideSubtype(type, self)))
            {
                ctx.Report(id, reported);
            }
        }
    }

    // The node to report and the node whose operation holds the tested types, when `this` is the tested value.
    private static (SyntaxNode Reported, SyntaxNode Tested)? Test(SyntaxNode node)
    {
        var value = node;
        while (value.Parent is ParenthesizedExpressionSyntax parenthesized)
        {
            value = parenthesized;
        }

        return value.Parent switch
        {
            BinaryExpressionSyntax binary when binary.Left == value && binary.Kind() is SyntaxKind.IsExpression or SyntaxKind.AsExpression => (binary, binary),
            IsPatternExpressionSyntax pattern when pattern.Expression == value => (pattern, pattern),
            SwitchExpressionSyntax switchExpression when switchExpression.GoverningExpression == value => (node, switchExpression),
            SwitchStatementSyntax switchStatement when switchStatement.Expression == value => (node, switchStatement),
            _ => null,
        };
    }

    private static IEnumerable<ITypeSymbol> TestedTypes(SemanticModel model, SyntaxNode tested) =>
        model.GetOperation(tested) switch
        {
            IIsTypeOperation isType => [isType.TypeOperand],
            IConversionOperation { Type: { } type } => [type],
            IIsPatternOperation isPattern => Matched(isPattern.Pattern),
            ISwitchExpressionOperation switchExpression => switchExpression.Arms.SelectMany(arm => Matched(arm.Pattern)),
            ISwitchOperation switchStatement => switchStatement.Cases
                .SelectMany(section => section.Clauses.OfType<IPatternCaseClauseOperation>())
                .SelectMany(clause => Matched(clause.Pattern)),
            _ => [],
        };

    // The types a top-level pattern tests the value for; property subpatterns test other values.
    private static IEnumerable<ITypeSymbol> Matched(IPatternOperation pattern) =>
        pattern switch
        {
            ITypePatternOperation type => [type.MatchedType],
            IDeclarationPatternOperation { MatchedType: { } matched } => [matched],
            IRecursivePatternOperation recursive => [recursive.MatchedType],
            INegatedPatternOperation negated => Matched(negated.Pattern),
            IBinaryPatternOperation binary => Matched(binary.LeftPattern).Concat(Matched(binary.RightPattern)),
            _ => [],
        };

    // A class deriving from the containing type, not nested inside it (D8).
    private static bool IsOutsideSubtype(ITypeSymbol type, INamedTypeSymbol self)
    {
        if (type.TypeKind != TypeKind.Class || SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, self.OriginalDefinition) || IsNestedIn(type, self))
        {
            return false;
        }

        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(current.OriginalDefinition, self.OriginalDefinition))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsNestedIn(ITypeSymbol type, INamedTypeSymbol self)
    {
        for (var outer = type.ContainingType; outer is not null; outer = outer.ContainingType)
        {
            if (SymbolEqualityComparer.Default.Equals(outer.OriginalDefinition, self.OriginalDefinition))
            {
                return true;
            }
        }

        return false;
    }
}
