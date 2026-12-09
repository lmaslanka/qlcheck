// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// MD5 or SHA-1 hashing, by symbol (plan 15): Create and the static HashData methods on MD5 and SHA1 or a type
// derived from them, `new` of such a type, HashAlgorithm.Create and CryptoConfig.CreateFromName with a constant
// name for either, and IncrementalHash.CreateHash with HashAlgorithmName.MD5 or SHA1. HMACMD5 and HMACSHA1 are
// not reported: they are still sound as MACs. The advice names `SHA256.HashData` only where every target has it
// (.NET 5, plan 40); below it, `SHA256.Create()` and `ComputeHash`.
internal static class WeakHashPattern
{
    private const string BeforeHashDataMessage = "MD5 and SHA-1 are broken for security use. Use SHA-256 or stronger, for example `SHA256.Create()` and `ComputeHash`. If this hash is not used for security (a checksum, ETag or cache key), tell the user; once they confirm, add `// qlcheck-ignore: no-weak-hash checked-on:<YYYY-MM-DD>` on this line or the line above.";

    private const string HashDataApi = "M:System.Security.Cryptography.SHA256.HashData(System.Byte[])~System.Byte[]";

    private const string Md5Type = "System.Security.Cryptography.MD5";

    private const string Sha1Type = "System.Security.Cryptography.SHA1";

    private const string HashAlgorithmType = "System.Security.Cryptography.HashAlgorithm";

    private const string CryptoConfigType = "System.Security.Cryptography.CryptoConfig";

    private const string IncrementalHashType = "System.Security.Cryptography.IncrementalHash";

    private const string HashAlgorithmNameType = "System.Security.Cryptography.HashAlgorithmName";

    private const string CreateMethod = "Create";

    private const string CreateFromNameMethod = "CreateFromName";

    private const string CreateHashMethod = "CreateHash";

    private static readonly HashSet<string> WeakTypeMethods = new(StringComparer.Ordinal)
    {
        CreateMethod, "HashData", "TryHashData", "HashDataAsync",
    };

    private static readonly HashSet<string> WeakAlgorithmNames = new(StringComparer.Ordinal) { "MD5", "SHA1" };

    // The names CryptoConfig maps to MD5 or SHA-1.
    private static readonly HashSet<string> WeakConfigNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "MD5", "SHA", "SHA1", "SHA-1",
        Md5Type, Sha1Type,
        "System.Security.Cryptography.MD5CryptoServiceProvider", "System.Security.Cryptography.MD5Cng",
        "System.Security.Cryptography.SHA1CryptoServiceProvider", "System.Security.Cryptography.SHA1Managed",
        "System.Security.Cryptography.SHA1Cng",
    };

    public static void Apply(WalkContext ctx, string id) =>
        CryptoFactories.Report(
            ctx,
            id,
            TargetFrameworks.Allow(ctx, HashDataApi) ? ctx.Message(id) : BeforeHashDataMessage,
            invocation => IsWeakCall(ctx, invocation),
            IsWeakType);

    private static bool IsWeakType(ITypeSymbol? type) => Symbols.Is(type, Md5Type) || Symbols.Is(type, Sha1Type);

    private static bool IsWeakCall(WalkContext ctx, InvocationExpressionSyntax invocation)
    {
        if (Symbols.SymbolOf(ctx, invocation) is not IMethodSymbol method)
        {
            return false;
        }

        if (IsWeakType(method.ContainingType))
        {
            return WeakTypeMethods.Contains(method.Name);
        }

        return (method.Name, Symbols.QualifiedName(method.ContainingType)) switch
        {
            (CreateMethod, HashAlgorithmType) or (CreateFromNameMethod, CryptoConfigType) => CryptoFactories.NamesOneOf(ctx, invocation, WeakConfigNames),
            (CreateHashMethod, IncrementalHashType) => PassesWeakAlgorithmName(ctx, invocation),
            _ => false,
        };
    }


    // The first argument is HashAlgorithmName.MD5 or HashAlgorithmName.SHA1.
    private static bool PassesWeakAlgorithmName(WalkContext ctx, InvocationExpressionSyntax invocation) =>
        invocation.ArgumentList.Arguments.FirstOrDefault() is { } argument
        && Symbols.SymbolOf(ctx, argument.Expression) is IPropertySymbol property
        && Symbols.QualifiedName(property.ContainingType) == HashAlgorithmNameType
        && WeakAlgorithmNames.Contains(property.Name);
}
