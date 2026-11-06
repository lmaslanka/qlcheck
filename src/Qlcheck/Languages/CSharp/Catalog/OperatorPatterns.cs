// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Qlcheck.Languages.CSharp.Catalog;

// Rows about overloaded operators (plan 12). The compiler already rejects `==` without `!=` (CS0216) and warns about
// `==` without `Equals` or `GetHashCode` (CS0660, CS0661), so these rows report only what it does not.
internal static class OperatorPatterns
{
    private static readonly HashSet<SyntaxKind> ArithmeticOperators =
    [
        SyntaxKind.PlusToken, SyntaxKind.MinusToken, SyntaxKind.AsteriskToken, SyntaxKind.SlashToken, SyntaxKind.PercentToken,
    ];

    // Like Sonar's S3875: a class that overloads `==`, so `==` no longer means reference equality for it.
    public static void NoEqualityOnReference(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.ClassDeclaration))
        {
            foreach (var op in Operators((ClassDeclarationSyntax)node).Where(op => op.OperatorToken.IsKind(SyntaxKind.EqualsEqualsToken)))
            {
                ctx.Report(id, op.OperatorToken);
            }
        }
    }

    // Like Sonar's S4050: a type with a binary arithmetic operator but no `==`, so values that add up alike do not
    // compare alike.
    public static void OperatorsConsistent(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Tree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>())
        {
            var operators = Operators(node).ToList();
            var arithmetic = operators.FirstOrDefault(op => op.ParameterList.Parameters.Count == 2 && ArithmeticOperators.Contains(op.OperatorToken.Kind()));
            if (arithmetic is not null && node is not RecordDeclarationSyntax
                && !operators.Any(op => op.OperatorToken.IsKind(SyntaxKind.EqualsEqualsToken)))
            {
                ctx.Report(id, node.Identifier, $"It overloads `{arithmetic.OperatorToken.Text}` but not `==`; add `==`, `!=`, `Equals` and `GetHashCode`.");
            }
        }
    }

    private static IEnumerable<OperatorDeclarationSyntax> Operators(TypeDeclarationSyntax type) =>
        type.Members.OfType<OperatorDeclarationSyntax>();
}
