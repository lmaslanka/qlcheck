// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using Qlcheck.Languages.CSharp.Catalog.Queries;
using Qlcheck.Secrets;

namespace Qlcheck.Languages.CSharp.Catalog;

// A password-named value hashed with a fast hash, or stored as plaintext on an EF Core entity (plan 15).
// Fast hash: ComputeHash, TryComputeHash or ComputeHashAsync on a HashAlgorithm, HMACs included, or the static
// HashData, TryHashData or HashDataAsync of a HashAlgorithm type, reported on the call.
// Storage: an assignment, by `=` or in an object initializer, to a string property or field of an entity type
// whose name has a password word (PasswordHash included), reported on the assignment. DTOs, options and
// connection-string builders are not entities: they hold a plaintext password by design.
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

        foreach (var node in ctx.Nodes(SyntaxKind.SimpleAssignmentExpression))
        {
            var assignment = (AssignmentExpressionSyntax)node;
            if (IsEntityPasswordMember(ctx, assignment) && PasswordValues.IsPasswordNamed(ctx.Model, assignment.Right))
            {
                ctx.Report(id, assignment);
            }
        }
    }

    private static bool IsEntityPasswordMember(WalkContext ctx, AssignmentExpressionSyntax assignment) =>
        ctx.Model.GetOperation(assignment) is ISimpleAssignmentOperation { Target: IMemberReferenceOperation target }
        && target.Member is IPropertySymbol { Type.SpecialType: SpecialType.System_String } or IFieldSymbol { Type.SpecialType: SpecialType.System_String }
        && SecretNames.HasPasswordWord(target.Member.Name)
        && EntityTypes.IsEntity(ctx.Model.Compilation, target.Instance?.Type);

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
