// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// The `paramName` sites of the ArgumentException family and the parameters a literal there can name (plan 34,
// design 7). `prefer-nameof` takes a literal that names a parameter in scope; plan 28's `argument-exception-name`
// takes one that names none.
internal static class ParamNameArguments
{
    private const string ParamNameParameter = "paramName";

    private const string ArgumentExceptionType = "System.ArgumentException";

    private const string ValueParameter = "value";

    // String literals passed as `paramName` to a constructor or static method of ArgumentException or a derived
    // type (`new ArgumentNullException("x")`, `ArgumentNullException.ThrowIfNull(arg, "x")`), named or positional.
    public static IEnumerable<LiteralExpressionSyntax> Literals(WalkContext ctx) =>
        ctx.Nodes(SyntaxKind.Argument)
            .Cast<ArgumentSyntax>()
            .Where(argument => argument.Expression.IsKind(SyntaxKind.StringLiteralExpression) && IsParamName(ctx.Model, argument))
            .Select(argument => (LiteralExpressionSyntax)argument.Expression);

    // Walking out from the node to its type: the parameters of each enclosing method, constructor, operator,
    // local function, lambda and anonymous method, an enclosing indexer's, `value` in a set, init, add or remove
    // accessor, and the type's primary-constructor parameters. Each as its name and as written (`@class`).
    public static IEnumerable<(string Name, string Written)> InScope(SyntaxNode node)
    {
        foreach (var ancestor in node.Ancestors())
        {
            foreach (var parameter in DeclaredBy(ancestor))
            {
                yield return (parameter.Identifier.ValueText, parameter.Identifier.Text);
            }

            if (ancestor is AccessorDeclarationSyntax accessor && HasValue(accessor))
            {
                yield return (ValueParameter, ValueParameter);
            }

            if (ancestor is BaseTypeDeclarationSyntax)
            {
                yield break;
            }
        }
    }

    private static bool IsParamName(SemanticModel model, ArgumentSyntax argument) =>
        model.GetOperation(argument) is IArgumentOperation { Parameter: { Name: ParamNameParameter, ContainingSymbol: IMethodSymbol method } }
        && (method.MethodKind == MethodKind.Constructor || method.IsStatic)
        && Symbols.Is(method.ContainingType, ArgumentExceptionType);

    private static IEnumerable<ParameterSyntax> DeclaredBy(SyntaxNode node) =>
        node switch
        {
            BaseMethodDeclarationSyntax method => method.ParameterList.Parameters,
            LocalFunctionStatementSyntax local => local.ParameterList.Parameters,
            ParenthesizedLambdaExpressionSyntax lambda => lambda.ParameterList.Parameters,
            SimpleLambdaExpressionSyntax lambda => [lambda.Parameter],
            AnonymousMethodExpressionSyntax { ParameterList: { } list } => list.Parameters,
            IndexerDeclarationSyntax indexer => indexer.ParameterList.Parameters,
            TypeDeclarationSyntax { ParameterList: { } list } => list.Parameters,
            _ => [],
        };

    private static bool HasValue(AccessorDeclarationSyntax accessor) =>
        accessor.Kind() is SyntaxKind.SetAccessorDeclaration or SyntaxKind.InitAccessorDeclaration
            or SyntaxKind.AddAccessorDeclaration or SyntaxKind.RemoveAccessorDeclaration;
}
