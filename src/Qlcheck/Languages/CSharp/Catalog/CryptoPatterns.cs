// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// The crypto revivals of plan 32: sound algorithms made unsafe by how they are called. Types and members match by
// qualified name, so derived types count and user types that share a name do not. Test files are included (D9).
internal static class CryptoPatterns
{
    private const string SignedXmlType = "System.Security.Cryptography.Xml.SignedXml";

    private const string CheckSignatureMethod = "CheckSignature";

    private const string CipherModeType = "System.Security.Cryptography.CipherMode";

    private const string EcbMember = "ECB";

    private const string SymmetricType = "System.Security.Cryptography.SymmetricAlgorithm";

    private const string RsaType = "System.Security.Cryptography.RSA";

    private const string CspType = "System.Security.Cryptography.RSACryptoServiceProvider";

    private const string PaddingType = "System.Security.Cryptography.RSAEncryptionPadding";

    private const string Pkcs1Member = "Pkcs1";

    private const string PaddingParameter = "padding";

    private const string OaepParameter = "fOAEP";

    private const string EcbDetail = "This is ECB mode: use `AesGcm`, or `CipherMode.CBC` with a random IV and an HMAC.";

    private const string Pkcs1Detail = "This is RSA encryption with PKCS#1 v1.5 padding: use `RSAEncryptionPadding.OaepSHA256`.";

    private const string OaepDetail = "`fOAEP: false` is RSA encryption with PKCS#1 v1.5 padding: pass `fOAEP: true`.";

    private static readonly HashSet<string> EcbMethods = new(StringComparer.Ordinal) { "EncryptEcb", "TryEncryptEcb", "DecryptEcb", "TryDecryptEcb" };

    private static readonly HashSet<string> RsaEncryptMethods = new(StringComparer.Ordinal) { "Encrypt", "TryEncrypt" };

    private const string IgnoredDetail = "Here the result is ignored, so every document is accepted, signed or not: act on it.";

    // validate-xml-signature (D1): `SignedXml.CheckSignature()` with no arguments, which trusts the key the document
    // carries, and any `CheckSignature` overload whose result is dropped. Finding on the invocation.
    public static void XmlSignature(WalkContext ctx, string id)
    {
        foreach (var invocation in ctx.Nodes(SyntaxKind.InvocationExpression).OfType<InvocationExpressionSyntax>())
        {
            if (ctx.Model.GetSymbolInfo(invocation).Symbol is not IMethodSymbol { Name: CheckSignatureMethod } method
                || !Symbols.Is(method.ContainingType, SignedXmlType))
            {
                continue;
            }

            if (invocation.Parent is ExpressionStatementSyntax)
            {
                ctx.Report(id, invocation, IgnoredDetail);
            }
            else if (method.Parameters.Length == 0)
            {
                ctx.Report(id, invocation);
            }
            else
            {
                continue;
            }
        }
    }

    // secure-cipher-mode (D7): `CipherMode.ECB` where `SetValues.IsSet` (chosen, not read); the one-shot ECB methods
    // of `SymmetricAlgorithm`; `Encrypt`/`TryEncrypt` on an `RSA` with `RSAEncryptionPadding.Pkcs1`; and
    // `RSACryptoServiceProvider.Encrypt` with a constant `false` `fOAEP`. Decryption with PKCS#1 is not reported (old
    // data must still be read), nor `PaddingMode.None`. Finding on the `ECB` reference, the call or the padding argument.
    public static void CipherMode(WalkContext ctx, string id)
    {
        foreach (var name in ctx.Nodes(SyntaxKind.IdentifierName).OfType<IdentifierNameSyntax>())
        {
            if (name.Identifier.ValueText == EcbMember && IsMember(ctx.Model, name, CipherModeType))
            {
                ExpressionSyntax reference = name.Parent is MemberAccessExpressionSyntax access && access.Name == name ? access : name;
                if (SetValues.IsSet(reference))
                {
                    ctx.Report(id, reference, EcbDetail);
                }
            }
        }

        foreach (var invocation in ctx.Nodes(SyntaxKind.InvocationExpression).OfType<InvocationExpressionSyntax>())
        {
            if (ctx.Model.GetSymbolInfo(invocation).Symbol is IMethodSymbol method && WeakCipherCall(ctx.Model, invocation, method) is { } finding)
            {
                ctx.Report(id, finding.Node, finding.Detail);
            }
        }
    }

    private static (SyntaxNode Node, string Detail)? WeakCipherCall(SemanticModel model, InvocationExpressionSyntax invocation, IMethodSymbol method)
    {
        if (EcbMethods.Contains(method.Name) && Symbols.Is(method.ContainingType, SymmetricType))
        {
            return (invocation, EcbDetail);
        }

        if (!RsaEncryptMethods.Contains(method.Name) || !Symbols.Is(method.ContainingType, RsaType))
        {
            return null;
        }

        if (Argument(model, invocation, PaddingParameter) is { } padding && IsMember(model, padding, PaddingType, Pkcs1Member))
        {
            return (padding, Pkcs1Detail);
        }

        return Symbols.Is(method.ContainingType, CspType) && Argument(model, invocation, OaepParameter) is { } oaep && model.GetConstantValue(oaep).Value is false
            ? (oaep, OaepDetail)
            : null;
    }

    // The expression names a static member of the type (the member named, when given).
    private static bool IsMember(SemanticModel model, ExpressionSyntax expression, string type, string? member = null) =>
        model.GetSymbolInfo(expression).Symbol is { ContainingType: { } owner } symbol
        && Symbols.QualifiedName(owner) == type
        && (member is null || symbol.Name == member);

    // The expression written for the named parameter of a call or creation, by name or position.
    private static ExpressionSyntax? Argument(SemanticModel model, SyntaxNode call, string parameter)
    {
        var arguments = model.GetOperation(call) switch
        {
            IInvocationOperation invocation => invocation.Arguments,
            IObjectCreationOperation creation => creation.Arguments,
            _ => [],
        };
        return arguments.FirstOrDefault(argument => argument.ArgumentKind == ArgumentKind.Explicit && argument.Parameter?.Name == parameter)?.Syntax is ArgumentSyntax syntax
            ? syntax.Expression
            : null;
    }
}
