// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// DES, 3DES and RC2, by symbol (plan 34, D5): Create on DES, TripleDES or RC2 or a type derived from them, `new` of
// such a type, and SymmetricAlgorithm.Create or CryptoConfig.CreateFromName with a constant name for one of them.
// Modelled on WeakHashPattern.
internal static class WeakCipherPattern
{
    private const string DesType = "System.Security.Cryptography.DES";

    private const string TripleDesType = "System.Security.Cryptography.TripleDES";

    private const string Rc2Type = "System.Security.Cryptography.RC2";

    private const string SymmetricAlgorithmType = "System.Security.Cryptography.SymmetricAlgorithm";

    private const string CryptoConfigType = "System.Security.Cryptography.CryptoConfig";

    private const string CreateMethod = "Create";

    private const string CreateFromNameMethod = "CreateFromName";

    private static readonly string[] WeakTypes = [DesType, TripleDesType, Rc2Type];

    // The names CryptoConfig maps to DES, 3DES or RC2.
    private const string BeforeAesGcmMessage = "DES, 3DES (`TripleDES`) and RC2 are broken or deprecated ciphers. Use AES: `Aes.Create()`. If a protocol or existing data requires this cipher, tell the user; once they confirm, add `// qlcheck-ignore: robust-cipher checked-on:<YYYY-MM-DD>` on this line or the line above.";

    // .NET Core 3.0 and .NET Standard 2.1, never .NET Framework (plan 40): below it the advice names `Aes.Create()` only.
    private const string AesGcmApi = "T:System.Security.Cryptography.AesGcm";

    private static readonly HashSet<string> WeakConfigNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "DES", "3DES", "TripleDES", "Triple DES", "RC2",
        DesType, TripleDesType, Rc2Type,
        "System.Security.Cryptography.DESCryptoServiceProvider",
        "System.Security.Cryptography.TripleDESCryptoServiceProvider",
        "System.Security.Cryptography.RC2CryptoServiceProvider",
    };

    public static void Apply(WalkContext ctx, string id) =>
        CryptoFactories.Report(
            ctx,
            id,
            TargetFrameworks.Allow(ctx, AesGcmApi) ? ctx.Message(id) : BeforeAesGcmMessage,
            invocation => IsWeakCall(ctx, invocation),
            IsWeakType);

    private static bool IsWeakType(ITypeSymbol? type) => Array.Exists(WeakTypes, weak => Symbols.Is(type, weak));

    private static bool IsWeakCall(WalkContext ctx, InvocationExpressionSyntax invocation)
    {
        if (Symbols.SymbolOf(ctx, invocation) is not IMethodSymbol method)
        {
            return false;
        }

        if (IsWeakType(method.ContainingType))
        {
            return method.Name == CreateMethod;
        }

        return (method.Name, Symbols.QualifiedName(method.ContainingType)) switch
        {
            (CreateMethod, SymmetricAlgorithmType) or (CreateFromNameMethod, CryptoConfigType) => CryptoFactories.NamesOneOf(ctx, invocation, WeakConfigNames),
            _ => false,
        };
    }
}
