// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Qlcheck.Languages.CSharp.Catalog;

// use-value-keyword (plan 28, Syntax, D17): a `set`, `init`, `add` or `remove` accessor with a body or expression
// body in which no `IdentifierName` is `value`. A body that only throws and an empty block are skipped. Generated files
// are skipped. Finding on the accessor keyword.
internal static class UseValueKeywordPattern
{
    private const string ValueName = "value";

    private static readonly SyntaxKind[] Accessors =
    [
        SyntaxKind.SetAccessorDeclaration, SyntaxKind.InitAccessorDeclaration, SyntaxKind.AddAccessorDeclaration, SyntaxKind.RemoveAccessorDeclaration,
    ];

    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var node in Accessors.SelectMany(ctx.Nodes))
        {
            var accessor = (AccessorDeclarationSyntax)node;
            SyntaxNode? body = (SyntaxNode?)accessor.Body ?? accessor.ExpressionBody;
            if (body is not null
                && !IsDeliberateNoOp(accessor)
                && !body.DescendantNodes().OfType<IdentifierNameSyntax>().Any(name => name.Identifier.ValueText == ValueName))
            {
                ctx.Report(id, accessor.Keyword);
            }
        }
    }

    // `{ }`, `{ throw ...; }` or `=> throw ...`.
    private static bool IsDeliberateNoOp(AccessorDeclarationSyntax accessor) =>
        accessor switch
        {
            { Body.Statements: [] } => true,
            { Body.Statements: [ThrowStatementSyntax] } => true,
            { ExpressionBody.Expression: ThrowExpressionSyntax } => true,
            _ => false,
        };
}
