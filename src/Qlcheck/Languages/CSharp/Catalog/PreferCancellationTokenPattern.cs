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
    private const string ExpressionType = "System.Linq.Expressions.Expression`1";

    public static void Apply(WalkContext ctx, string id)
    {
        foreach (var invocation in ctx.Nodes(SyntaxKind.InvocationExpression).OfType<InvocationExpressionSyntax>())
        {
            if (ctx.Model.GetSymbolInfo(invocation).Symbol is IMethodSymbol method
                && Overloads.TokenInScope(ctx.Model, invocation) is { } token
                && !IsExempt(ctx.Model, invocation)
                && LeftOutParameter(ctx.Model, invocation, method) is { } parameter)
            {
                var replacement = $"{invocation.Expression}({string.Join(", ", [.. invocation.ArgumentList.Arguments.Select(argument => argument.ToString()), $"{parameter}: {token.Name}"])})";
                ctx.ReportCustom(id, invocation, $"{ctx.Message(id)} The token in scope is `{token.Name}`.", replacement);
            }
        }
    }

    private static bool IsExempt(SemanticModel model, InvocationExpressionSyntax invocation) =>
        invocation.ArgumentList.Arguments.Any(argument => Overloads.IsToken(model.GetTypeInfo(argument.Expression).ConvertedType))
        || (model.GetOperation(invocation) is IInvocationOperation operation && operation.Arguments.Any(argument => argument.ArgumentKind == ArgumentKind.ParamArray))
        || invocation.Ancestors().OfType<AnonymousFunctionExpressionSyntax>().Any(lambda => Symbols.Is(model.GetTypeInfo(lambda).ConvertedType, ExpressionType));

    // The name of the token parameter the call leaves out: an optional one of this method, or the last one of an
    // accessible overload that takes the same parameters plus a token.
    private static string? LeftOutParameter(SemanticModel model, InvocationExpressionSyntax invocation, IMethodSymbol method)
    {
        if (method.Parameters.FirstOrDefault(parameter => parameter.IsOptional && Overloads.IsToken(parameter.Type)) is { } optional)
        {
            return optional.Name;
        }

        var original = (method.ReducedFrom ?? method).OriginalDefinition;
        return Overloads.Of(original)
            .FirstOrDefault(candidate => TakesOneMoreToken(original, candidate) && model.IsAccessible(invocation.SpanStart, candidate))
            ?.Parameters[^1].Name;
    }

    private static bool TakesOneMoreToken(IMethodSymbol method, IMethodSymbol candidate) =>
        candidate.IsStatic == method.IsStatic
        && candidate.TypeParameters.Length == method.TypeParameters.Length
        && candidate.Parameters.Length == method.Parameters.Length + 1
        && Overloads.IsToken(candidate.Parameters[^1].Type)
        && method.Parameters.Zip(candidate.Parameters).All(pair => Overloads.SameParameter(pair.First, pair.Second));
}
