// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// prefer-cancellation-token (plan 31, D9; CA2016): a call inside a function with a `CancellationToken` in scope (the
// token parameter of the nearest enclosing function that has one; none when that function has two or more) that
// leaves out an optional `CancellationToken` parameter, or that has an accessible overload in its type (base types
// too, for an instance method) with the same parameters and one more `CancellationToken` at the end. Not reported: a
// call that passes any token (`CancellationToken.None` and `default` included), a call in its expanded `params` form,
// and a call inside a lambda converted to an expression tree. Finding on the invocation; replacement: the call with
// `<parameter name>: <token>` appended; the detail names the token.
internal static class PreferCancellationTokenPattern
{
    private const string TokenType = "System.Threading.CancellationToken";

    private const string ExpressionType = "System.Linq.Expressions.Expression`1";

    public static void Apply(WalkContext ctx, string id)
    {
        foreach (var invocation in ctx.Nodes(SyntaxKind.InvocationExpression).OfType<InvocationExpressionSyntax>())
        {
            if (ctx.Model.GetSymbolInfo(invocation).Symbol is IMethodSymbol method
                && TokenInScope(ctx.Model, invocation) is { } token
                && !IsExempt(ctx.Model, invocation)
                && LeftOutParameter(ctx.Model, invocation, method) is { } parameter)
            {
                var replacement = $"{invocation.Expression}({string.Join(", ", [.. invocation.ArgumentList.Arguments.Select(argument => argument.ToString()), $"{parameter}: {token.Name}"])})";
                ctx.ReportCustom(id, invocation, $"{ctx.Message(id)} The token in scope is `{token.Name}`.", replacement);
            }
        }
    }

    private static bool IsToken(ITypeSymbol? type) => type is not null && Symbols.QualifiedName(type) == TokenType;

    // The token parameter of the nearest enclosing function that has one; null when it has two or more (D9).
    private static IParameterSymbol? TokenInScope(SemanticModel model, SyntaxNode node)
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

    private static bool IsExempt(SemanticModel model, InvocationExpressionSyntax invocation) =>
        invocation.ArgumentList.Arguments.Any(argument => IsToken(model.GetTypeInfo(argument.Expression).ConvertedType))
        || (model.GetOperation(invocation) is IInvocationOperation operation && operation.Arguments.Any(argument => argument.ArgumentKind == ArgumentKind.ParamArray))
        || invocation.Ancestors().OfType<AnonymousFunctionExpressionSyntax>().Any(lambda => Symbols.Is(model.GetTypeInfo(lambda).ConvertedType, ExpressionType));

    // The name of the token parameter the call leaves out: an optional one of this method, or the last one of an
    // accessible overload that takes the same parameters plus a token.
    private static string? LeftOutParameter(SemanticModel model, InvocationExpressionSyntax invocation, IMethodSymbol method)
    {
        if (method.Parameters.FirstOrDefault(parameter => parameter.IsOptional && IsToken(parameter.Type)) is { } optional)
        {
            return optional.Name;
        }

        var original = (method.ReducedFrom ?? method).OriginalDefinition;
        return Overloads(original)
            .FirstOrDefault(candidate => TakesOneMoreToken(original, candidate) && model.IsAccessible(invocation.SpanStart, candidate))
            ?.Parameters[^1].Name;
    }

    private static IEnumerable<IMethodSymbol> Overloads(IMethodSymbol method)
    {
        for (var type = method.ContainingType; type is not null; type = method.IsStatic ? null : type.BaseType)
        {
            foreach (var candidate in type.GetMembers(method.Name).OfType<IMethodSymbol>())
            {
                yield return candidate;
            }
        }
    }

    private static bool TakesOneMoreToken(IMethodSymbol method, IMethodSymbol candidate) =>
        candidate.IsStatic == method.IsStatic
        && candidate.TypeParameters.Length == method.TypeParameters.Length
        && candidate.Parameters.Length == method.Parameters.Length + 1
        && IsToken(candidate.Parameters[^1].Type)
        && method.Parameters.Zip(candidate.Parameters).All(pair => SameParameter(pair.First, pair.Second));

    private static bool SameParameter(IParameterSymbol left, IParameterSymbol right) =>
        left.RefKind == right.RefKind && left.Type.ToDisplayString() == right.Type.ToDisplayString();
}
