// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// Sibling overloads of a method, as `prefer-cancellation-token` and `prefer-async-overload` find them (plan 31, moved by
// plan 39): the members of a name in the method's type and, for an instance method, its base types; the parameter
// comparison; and the `CancellationToken` in scope at a node.
internal static class Overloads
{
    private const string TokenType = "System.Threading.CancellationToken";

    // The methods named `name` (the method's own name by default) in its type, and in its base types for an instance
    // method.
    public static IEnumerable<IMethodSymbol> Of(IMethodSymbol method, string? name = null)
    {
        for (var type = method.ContainingType; type is not null; type = method.IsStatic ? null : type.BaseType)
        {
            foreach (var candidate in type.GetMembers(name ?? method.Name).OfType<IMethodSymbol>())
            {
                yield return candidate;
            }
        }
    }

    public static bool SameParameter(IParameterSymbol left, IParameterSymbol right) =>
        left.RefKind == right.RefKind && left.Type.ToDisplayString() == right.Type.ToDisplayString();

    public static bool IsToken(ITypeSymbol? type) => type is not null && Symbols.QualifiedName(type) == TokenType;

    // The token parameter of the nearest enclosing function that has one; null when it has two or more (plan 31, D9).
    public static IParameterSymbol? TokenInScope(SemanticModel model, SyntaxNode node)
    {
        foreach (var function in node.Ancestors())
        {
            var symbol = function switch
            {
                BaseMethodDeclarationSyntax or LocalFunctionStatementSyntax => model.GetDeclaredSymbol(function) as IMethodSymbol,
                AnonymousFunctionExpressionSyntax => model.GetSymbolInfo(function).Symbol as IMethodSymbol,
                _ => null,
            };
            var tokens = symbol?.Parameters.Where(parameter => IsToken(parameter.Type)).ToList() ?? [];
            if (tokens.Count > 0)
            {
                return tokens.Count == 1 ? tokens[0] : null;
            }
        }

        return null;
    }
}
