// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// A password-named value hashed with a fast hash (plan 15): ComputeHash, TryComputeHash or ComputeHashAsync on a
// HashAlgorithm, HMACs included, or the static HashData, TryHashData or HashDataAsync of a HashAlgorithm type.
internal static class PlaintextPasswordPattern
{
    private const string HashAlgorithmType = "System.Security.Cryptography.HashAlgorithm";

    private const string SourceParameter = "source";

    private static readonly HashSet<string> InstanceHashMethods = new(StringComparer.Ordinal)
    {
        "ComputeHash", "TryComputeHash", "ComputeHashAsync",
    };

    private static readonly HashSet<string> StaticHashMethods = new(StringComparer.Ordinal)
    {
        "HashData", "TryHashData", "HashDataAsync",
    };

    public static void Apply(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.InvocationExpression))
        {
            if (HashedInput(ctx, node) is { } input && PasswordValues.IsPasswordNamed(ctx.Model, input))
            {
                ctx.Report(id, node);
            }
        }
    }

    // The data argument of a fast hash call: the first argument of ComputeHash and its kin, the `source` of HashData.
    private static ExpressionSyntax? HashedInput(WalkContext ctx, SyntaxNode node)
    {
        if (ctx.Model.GetOperation(node) is not IInvocationOperation { TargetMethod: var method } call
            || !Symbols.Is(method.ContainingType, HashAlgorithmType))
        {
            return null;
        }

        Func<IParameterSymbol, bool>? isInput = method switch
        {
            { IsStatic: false } when InstanceHashMethods.Contains(method.Name) => parameter => parameter.Ordinal == 0,
            { IsStatic: true } when StaticHashMethods.Contains(method.Name) => parameter => parameter.Name == SourceParameter,
            _ => null,
        };
        return isInput is null
            ? null
            : call.Arguments
                .Where(argument => argument.Parameter is { } parameter && isInput(parameter))
                .Select(argument => argument.Syntax)
                .OfType<ArgumentSyntax>()
                .Select(argument => argument.Expression)
                .FirstOrDefault();
    }
}
