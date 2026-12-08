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

    private const string ComparableName = "IComparable";

    // Like Sonar's S3875: a class that overloads `==`, so `==` no longer means reference equality for it. A class whose
    // base list names `IComparable` or `IComparable<T>` is a value by design, and comparable-equals asks it for `==`
    // (plan 27, D3).
    public static void NoEqualityOnReference(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.ClassDeclaration))
        {
            var declaration = (ClassDeclarationSyntax)node;
            if (IsComparable(declaration))
            {
                continue;
            }

            foreach (var op in Operators(declaration).Where(op => op.OperatorToken.IsKind(SyntaxKind.EqualsEqualsToken)))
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
            var arithmetic = operators.Find(op => op.ParameterList.Parameters is [_, _] && ArithmeticOperators.Contains(op.OperatorToken.Kind()));
            if (arithmetic is not null && node is not RecordDeclarationSyntax
                && !operators.Exists(op => op.OperatorToken.IsKind(SyntaxKind.EqualsEqualsToken)))
            {
                ctx.Report(id, node.Identifier, $"It overloads `{arithmetic.OperatorToken.Text}` but not `==`; add `==`, `!=`, `Equals` and `GetHashCode`.");
            }
        }
    }

    private static bool IsComparable(ClassDeclarationSyntax declaration) =>
        declaration.BaseList?.Types.Any(type => SimpleName(type.Type) == ComparableName) == true;

    private static string? SimpleName(TypeSyntax type) =>
        type switch
        {
            QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
            SimpleNameSyntax simple => simple.Identifier.ValueText,
            _ => null,
        };

    private static IEnumerable<OperatorDeclarationSyntax> Operators(TypeDeclarationSyntax type) =>
        type.Members.OfType<OperatorDeclarationSyntax>();
}
