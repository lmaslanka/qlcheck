// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Qlcheck.Languages.CSharp.Catalog.Queries;

internal static class LocalFacts
{
    public static IEnumerable<VariableDeclaratorSyntax> Declarators(SyntaxNode node)
    {
        if (node is not LocalDeclarationStatementSyntax local)
        {
            yield break;
        }

        foreach (var declarator in local.Declaration.Variables)
        {
            yield return declarator;
        }
    }

    public static bool Unused(VariableDeclaratorSyntax declarator)
    {
        var method = Shapes.Enclosing(declarator, SyntaxKind.MethodDeclaration);
        if (method is null)
        {
            return false;
        }

        var name = declarator.Identifier.Text;
        foreach (var token in method.DescendantTokens())
        {
            if (token.SpanStart == declarator.Identifier.SpanStart)
            {
                continue;
            }

            if (token.IsKind(SyntaxKind.IdentifierToken) && token.Text == name)
            {
                return false;
            }
        }

        return true;
    }

    // The symbol is assigned (`=`, a compound assignment, `++`/`--`) or passed by `ref`/`out` after `from` and before
    // `to`, in source order, within the function that contains `from` (plans 07 and 16). Source order is an
    // approximation of flow that errs toward "written".
    public static bool WrittenBetween(SemanticModel model, ISymbol symbol, SyntaxNode from, SyntaxNode to)
    {
        bool IsSymbol(SyntaxNode node) => SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(node).Symbol, symbol);
        var body = from.Ancestors().FirstOrDefault(ancestor => ancestor is BaseMethodDeclarationSyntax or AccessorDeclarationSyntax or LocalFunctionStatementSyntax or AnonymousFunctionExpressionSyntax) ?? from.SyntaxTree.GetRoot();
        return body.DescendantNodes()
            .Where(node => node.SpanStart > from.Span.End && node.SpanStart < to.SpanStart)
            .Any(node => node switch
            {
                AssignmentExpressionSyntax assignment => IsSymbol(assignment.Left),
                PrefixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.PreIncrementExpression or (int)SyntaxKind.PreDecrementExpression } unary => IsSymbol(unary.Operand),
                PostfixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.PostIncrementExpression or (int)SyntaxKind.PostDecrementExpression } unary => IsSymbol(unary.Operand),
                ArgumentSyntax argument => !argument.RefKindKeyword.IsKind(SyntaxKind.None) && IsSymbol(argument.Expression),
                _ => false,
            });
    }

    public static bool PrivateUnused(SyntaxNode node) => PrivateUnused(node, model: null);

    public static bool PrivateUnused(SyntaxNode node, SemanticModel? model)
    {
        if (!Shapes.HasModifier(node, SyntaxKind.PrivateKeyword))
        {
            return false;
        }

        var name = Names.Declared(node);
        if (name.Length == 0)
        {
            return false;
        }

        var type = ContainingType(node);
        if (type is null)
        {
            return false;
        }

        var uses = 0;
        foreach (var typePart in ContainingTypeParts(type, model))
        {
            foreach (var token in typePart.DescendantTokens())
            {
                if (token.IsKind(SyntaxKind.IdentifierToken) && token.Text == name)
                {
                    uses++;
                }
            }
        }

        return uses == 1;
    }

    private static IEnumerable<SyntaxNode> ContainingTypeParts(SyntaxNode type, SemanticModel? model)
    {
        if (model is not null && model.GetDeclaredSymbol(type) is INamedTypeSymbol { DeclaringSyntaxReferences.Length: > 1 } symbol)
        {
            foreach (var reference in symbol.DeclaringSyntaxReferences)
            {
                yield return reference.GetSyntax();
            }

            yield break;
        }

        yield return type;
    }

    private static SyntaxNode? ContainingType(SyntaxNode node)
    {
        for (var current = node.Parent; current is not null; current = current.Parent)
        {
            if (current is TypeDeclarationSyntax)
            {
                return current;
            }
        }

        return null;
    }
}
