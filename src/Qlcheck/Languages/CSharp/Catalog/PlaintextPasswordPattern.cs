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
// connection-string builders are not entities: they hold a plaintext password by design. The advice names the newest
// PBKDF2 API every target has (plan 40).
internal static class PlaintextPasswordPattern
{
    private const string Premise = "Do not store a password as plaintext or as a fast hash (SHA-256, MD5, HMAC). Hash it with `PasswordHasher<TUser>` from ASP.NET Core Identity, or with ";

    private const string Pbkdf2Advice = "`Rfc2898DeriveBytes.Pbkdf2`";

    private const string ConstructorAdvice = "`new Rfc2898DeriveBytes(password, salt, 600000, HashAlgorithmName.SHA256)`";

    private const string KeyDerivationAdvice = "`KeyDerivation.Pbkdf2` from the `Microsoft.AspNetCore.Cryptography.KeyDerivation` package";

    private const string Requirements = " using SHA-256, at least 600,000 iterations and a random 16-byte salt stored with the hash. Passwords already stored need rehashing, for example at each user's next sign-in: tell the user, because that needs a migration.";

    private const string Pbkdf2Api = "M:System.Security.Cryptography.Rfc2898DeriveBytes.Pbkdf2(System.String,System.Byte[],System.Int32,System.Security.Cryptography.HashAlgorithmName,System.Int32)~System.Byte[]";

    private const string ConstructorApi = "M:System.Security.Cryptography.Rfc2898DeriveBytes.#ctor(System.String,System.Byte[],System.Int32,System.Security.Cryptography.HashAlgorithmName)";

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
        var message = Message(ctx, id);
        foreach (var node in ctx.Nodes(SyntaxKind.InvocationExpression))
        {
            if (HashedInput(ctx, node) is { } input && PasswordValues.IsPasswordNamed(ctx.Model, input))
            {
                ctx.ReportCustom(id, node, message);
            }
        }

        foreach (var node in ctx.Nodes(SyntaxKind.SimpleAssignmentExpression))
        {
            var assignment = (AssignmentExpressionSyntax)node;
            if (IsEntityPasswordMember(ctx, assignment) && PasswordValues.IsPasswordNamed(ctx.Model, assignment.Right))
            {
                ctx.ReportCustom(id, assignment, message);
            }
        }
    }

    // The message naming the newest PBKDF2 every target has (plan 40, D5): `Rfc2898DeriveBytes.Pbkdf2` (.NET 6), the
    // constructor with a hash algorithm (.NET Core 2.0, .NET Standard 2.1, .NET Framework 4.7.2), else the
    // `KeyDerivation` package. With every API it is the json message.
    internal static string Compose(bool pbkdf2, bool constructor)
    {
        var advice = (pbkdf2, constructor) switch
        {
            (true, _) => Pbkdf2Advice,
            (_, true) => ConstructorAdvice,
            _ => KeyDerivationAdvice,
        };
        return $"{Premise}{advice}{Requirements}";
    }

    private static string Message(WalkContext ctx, string id) =>
        TargetFrameworks.Allow(ctx, Pbkdf2Api) ? ctx.Message(id) : Compose(pbkdf2: false, TargetFrameworks.Allow(ctx, ConstructorApi));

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
