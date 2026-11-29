// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// MD5 or SHA-1 hashing, by symbol (plan 15): Create and the static HashData methods on MD5 and SHA1 or a type
// derived from them, `new` of such a type, HashAlgorithm.Create and CryptoConfig.CreateFromName with a constant
// name for either, and IncrementalHash.CreateHash with HashAlgorithmName.MD5 or SHA1. HMACMD5 and HMACSHA1 are
// not reported: they are still sound as MACs.
internal static class WeakHashPattern
{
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

    public static void Apply(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.InvocationExpression))
        {
            if (IsWeakCall(ctx, (InvocationExpressionSyntax)node))
            {
                ctx.Report(id, node);
            }
        }

        foreach (var node in ctx.Nodes(SyntaxKind.ObjectCreationExpression).Concat(ctx.Nodes(SyntaxKind.ImplicitObjectCreationExpression)))
        {
            if (IsWeakType(Symbols.TypeOf(ctx, node)))
            {
                ctx.Report(id, node);
            }
        }
    }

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
            (CreateMethod, HashAlgorithmType) or (CreateFromNameMethod, CryptoConfigType) => NamesWeakAlgorithm(ctx, invocation),
            (CreateHashMethod, IncrementalHashType) => PassesWeakAlgorithmName(ctx, invocation),
            _ => false,
        };
    }

    // The first argument is a constant string CryptoConfig maps to MD5 or SHA-1.
    private static bool NamesWeakAlgorithm(WalkContext ctx, InvocationExpressionSyntax invocation) =>
        invocation.ArgumentList.Arguments.FirstOrDefault() is { } argument
        && ctx.Model.GetConstantValue(argument.Expression) is { HasValue: true, Value: string name }
        && WeakConfigNames.Contains(name);

    // The first argument is HashAlgorithmName.MD5 or HashAlgorithmName.SHA1.
    private static bool PassesWeakAlgorithmName(WalkContext ctx, InvocationExpressionSyntax invocation) =>
        invocation.ArgumentList.Arguments.FirstOrDefault() is { } argument
        && Symbols.SymbolOf(ctx, argument.Expression) is IPropertySymbol property
        && Symbols.QualifiedName(property.ContainingType) == HashAlgorithmNameType
        && WeakAlgorithmNames.Contains(property.Name);
}
