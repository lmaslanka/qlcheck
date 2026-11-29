// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Secrets;

namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// A value named as a password (`password`, `user.Password`, `pwdBytes`), by SecretNames: names about a password,
// such as PasswordHash or PasswordPolicy, do not count. The value is looked through Encoding.X.GetBytes, `+`,
// `??`, `?.` and interpolation holes; one password-named part is enough (plan 15).
internal static class PasswordValues
{
    private const string EncodingType = "System.Text.Encoding";

    private const string GetBytesMethod = "GetBytes";

    public static bool IsPasswordNamed(SemanticModel model, ExpressionSyntax expression) =>
        expression switch
        {
            IdentifierNameSyntax name => IsPasswordName(name.Identifier.ValueText),
            MemberAccessExpressionSyntax member => IsPasswordName(member.Name.Identifier.ValueText),
            MemberBindingExpressionSyntax binding => IsPasswordName(binding.Name.Identifier.ValueText),
            ConditionalAccessExpressionSyntax access => IsPasswordNamed(model, access.WhenNotNull),
            ParenthesizedExpressionSyntax parenthesized => IsPasswordNamed(model, parenthesized.Expression),
            BinaryExpressionSyntax binary when binary.IsKind(SyntaxKind.AddExpression) || binary.IsKind(SyntaxKind.CoalesceExpression) =>
                IsPasswordNamed(model, binary.Left) || IsPasswordNamed(model, binary.Right),
            InterpolatedStringExpressionSyntax interpolated => interpolated.Contents
                .OfType<InterpolationSyntax>()
                .Any(hole => IsPasswordNamed(model, hole.Expression)),
            InvocationExpressionSyntax invocation => EncodedArgument(model, invocation) is { } encoded && IsPasswordNamed(model, encoded),
            _ => false,
        };

    private static bool IsPasswordName(string name) => SecretNames.Classify(name) == SecretNameKind.Password;

    // The string of Encoding.X.GetBytes(s).
    private static ExpressionSyntax? EncodedArgument(SemanticModel model, InvocationExpressionSyntax invocation) =>
        invocation.ArgumentList.Arguments is [var argument]
        && model.GetSymbolInfo(invocation).Symbol is IMethodSymbol { Name: GetBytesMethod } method
        && Symbols.Is(method.ContainingType, EncodingType)
            ? argument.Expression
            : null;
}
