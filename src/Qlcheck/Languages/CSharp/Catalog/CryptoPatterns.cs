// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// The crypto revivals of plan 32 and the AEAD nonce of plan 35: sound algorithms made unsafe by how they are called. Types and members match by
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

    // Below `AesGcm` (.NET Core 3.0 and .NET Standard 2.1, never .NET Framework; plan 40).
    private const string BeforeAesGcmEcbDetail = "This is ECB mode: use `CipherMode.CBC` with a random IV and an HMAC.";

    private const string BeforeAesGcmModeMessage = "Do not encrypt with ECB mode or with RSA PKCS#1 v1.5 padding. ECB turns equal blocks into equal ciphertext, so patterns in the data show through; PKCS#1 v1.5 encryption is open to padding-oracle attacks. Use CBC with a random IV and an HMAC, and `RSAEncryptionPadding.OaepSHA256`. Data already encrypted this way stays exposed until re-encrypted: tell the user.";

    private const string AesGcmApi = "T:System.Security.Cryptography.AesGcm";

    private const string Pkcs1Detail = "This is RSA encryption with PKCS#1 v1.5 padding: use `RSAEncryptionPadding.OaepSHA256`.";

    private const string OaepDetail = "`fOAEP: false` is RSA encryption with PKCS#1 v1.5 padding: pass `fOAEP: true`.";

    private static readonly HashSet<string> EcbMethods = new(StringComparer.Ordinal) { "EncryptEcb", "TryEncryptEcb", "DecryptEcb", "TryDecryptEcb" };

    private static readonly HashSet<string> RsaEncryptMethods = new(StringComparer.Ordinal) { "Encrypt", "TryEncrypt" };

    private const string DsaType = "System.Security.Cryptography.DSA";

    private const string EcType = "System.Security.Cryptography.ECAlgorithm";

    private const string CurveType = "System.Security.Cryptography.ECCurve";

    private const string NamedCurvesType = "System.Security.Cryptography.ECCurve+NamedCurves";

    private const string FriendlyNameMethod = "CreateFromFriendlyName";

    private const string KeySizeProperty = "KeySize";

    private const string BeforeRsaCreateMessage = "This key is too short to resist attack: RSA and DSA keys need at least 2048 bits, elliptic curves at least 224. Use a 3072-bit RSA key or `ECDsa.Create(ECCurve.NamedCurves.nistP256)`. Keys already issued at this size must be replaced: tell the user.";

    // .NET Core 2.0, .NET Standard 2.1 and .NET Framework 4.7.2 (plan 40).
    private const string RsaCreateApi = "M:System.Security.Cryptography.RSA.Create(System.Int32)~System.Security.Cryptography.RSA";

    private const string RsaFamily = "RSA";

    private const string DsaFamily = "DSA";

    private const string EcFamily = "elliptic-curve";

    private const int ShortCurve = 160;

    private const int MediumCurve = 192;

    private static readonly HashSet<string> SizeParameters = new(StringComparer.Ordinal) { "keySizeInBits", "dwKeySize", "keySize" };

    // Curves under 224 bits by `NamedCurves` property or friendly name (D2).
    private static readonly Dictionary<string, int> SmallCurves = new(StringComparer.OrdinalIgnoreCase)
    {
        ["nistP192"] = MediumCurve,
        ["prime192v1"] = MediumCurve,
        ["secp192r1"] = MediumCurve,
        ["secp192k1"] = MediumCurve,
        ["secp160r1"] = ShortCurve,
        ["secp160r2"] = ShortCurve,
        ["secp160k1"] = ShortCurve,
        ["brainpoolP160r1"] = ShortCurve,
        ["brainpoolP160t1"] = ShortCurve,
        ["brainpoolP192r1"] = MediumCurve,
        ["brainpoolP192t1"] = MediumCurve,
    };

    private const string IvProperty = "IV";

    private const string CreateEncryptorMethod = "CreateEncryptor";

    private const string RgbIvParameter = "rgbIV";

    private const string IvParameter = "iv";

    private static readonly HashSet<string> IvEncryptMethods = new(StringComparer.Ordinal) { "EncryptCbc", "EncryptCfb", "TryEncryptCbc", "TryEncryptCfb" };

    private const string BeforeGetBytesIvMessage = "Do not encrypt with a fixed IV. Under the same key, equal messages then give equal ciphertext, and messages that start alike can be told apart. Generate a new IV for each message (`aes.GenerateIV()`) and store it with the ciphertext; it need not be secret.";

    private const string GetBytesApi = "M:System.Security.Cryptography.RandomNumberGenerator.GetBytes(System.Int32)~System.Byte[]";

    private const string EncryptMethod = "Encrypt";

    private const string NonceParameter = "nonce";

    private const string FixedNonceDetail = "This nonce is fixed: it holds the same bytes on every run.";

    private const string OnceNonceDetail = "This nonce is a readonly field generated once and reused for every message.";

    private const string LoopNonceDetail = "This nonce is made once before the loop and reused for every message the loop encrypts.";

    private static readonly HashSet<string> AeadTypes = new(StringComparer.Ordinal)
    {
        "System.Security.Cryptography.AesGcm",
        "System.Security.Cryptography.AesCcm",
        "System.Security.Cryptography.ChaCha20Poly1305",
    };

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
    // The message and the ECB detail name `AesGcm` only where every target has it (plan 40).
    public static void CipherMode(WalkContext ctx, string id)
    {
        var (message, ecbDetail) = TargetFrameworks.Allow(ctx, AesGcmApi)
            ? (ctx.Message(id), EcbDetail)
            : (BeforeAesGcmModeMessage, BeforeAesGcmEcbDetail);
        foreach (var reference in EcbChoices(ctx))
        {
            ctx.ReportCustom(id, reference, $"{message} {ecbDetail}");
        }

        foreach (var invocation in ctx.Nodes(SyntaxKind.InvocationExpression).OfType<InvocationExpressionSyntax>())
        {
            if (ctx.Model.GetSymbolInfo(invocation).Symbol is IMethodSymbol method && WeakCipherCall(ctx.Model, invocation, method, ecbDetail) is { } finding)
            {
                ctx.ReportCustom(id, finding.Node, $"{message} {finding.Detail}");
            }
        }
    }

    // Each `CipherMode.ECB` reference that is set (chosen, not read).
    private static IEnumerable<ExpressionSyntax> EcbChoices(WalkContext ctx)
    {
        foreach (var name in ctx.Nodes(SyntaxKind.IdentifierName).OfType<IdentifierNameSyntax>())
        {
            if (name.Identifier.ValueText == EcbMember && IsMember(ctx.Model, name, CipherModeType))
            {
                ExpressionSyntax reference = name.Parent is MemberAccessExpressionSyntax access && access.Name == name ? access : name;
                if (SetValues.IsSet(reference))
                {
                    yield return reference;
                }
            }
        }
    }

    private static (SyntaxNode Node, string Detail)? WeakCipherCall(SemanticModel model, InvocationExpressionSyntax invocation, IMethodSymbol method, string ecbDetail)
    {
        if (EcbMethods.Contains(method.Name) && Symbols.Is(method.ContainingType, SymmetricType))
        {
            return (invocation, ecbDetail);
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

    // strong-crypto-key (D2, D3): a constant key size under the family's minimum (RSA and DSA 2048, elliptic curves
    // 224; the family from the constructor's or method's type, or the `KeySize` receiver's), as a `keySizeInBits`,
    // `dwKeySize` or `keySize` argument or a `KeySize` assignment; and a curve under 224 bits, by `NamedCurves`
    // property or constant friendly name. A receiver typed only `AsymmetricAlgorithm` and parameterless constructors
    // are not judged. Finding on the size or the curve reference; the detail gives family, size and minimum. The advice
    // names `RSA.Create(3072)` only where every target has it (plan 40).
    public static void KeySize(WalkContext ctx, string id)
    {
        var message = TargetFrameworks.Allow(ctx, RsaCreateApi) ? ctx.Message(id) : BeforeRsaCreateMessage;
        var calls = ctx.Nodes(SyntaxKind.InvocationExpression)
            .Concat(ctx.Nodes(SyntaxKind.ObjectCreationExpression))
            .Concat(ctx.Nodes(SyntaxKind.ImplicitObjectCreationExpression));
        foreach (var call in calls)
        {
            if (ctx.Model.GetSymbolInfo(call).Symbol is IMethodSymbol method)
            {
                ReportSizeArguments(ctx, id, message, call, method);
                ReportFriendlyCurve(ctx, id, message, call, method);
            }
        }

        foreach (var assignment in ctx.Nodes(SyntaxKind.SimpleAssignmentExpression).OfType<AssignmentExpressionSyntax>())
        {
            if (ctx.Model.GetSymbolInfo(assignment.Left).Symbol is IPropertySymbol { Name: KeySizeProperty } && Family(ctx.Model.GetTypeInfo(Receiver(assignment)).Type) is { } family)
            {
                ReportShort(ctx, id, message, assignment.Right, family);
            }
        }

        foreach (var access in ctx.Nodes(SyntaxKind.SimpleMemberAccessExpression).OfType<MemberAccessExpressionSyntax>())
        {
            if (IsMember(ctx.Model, access, NamedCurvesType) && SmallCurves.TryGetValue(access.Name.Identifier.ValueText, out var bits))
            {
                ctx.ReportCustom(id, access, $"{message} {KeyDetail(EcFamily, bits, Thresholds.EcMinKeyBits)}");
            }
        }
    }

    private static void ReportSizeArguments(WalkContext ctx, string id, string message, SyntaxNode call, IMethodSymbol method)
    {
        if (Family(method.ContainingType) is not { } family)
        {
            return;
        }

        foreach (var parameter in method.Parameters.Where(parameter => SizeParameters.Contains(parameter.Name)))
        {
            if (Argument(ctx.Model, call, parameter.Name) is { } size)
            {
                ReportShort(ctx, id, message, size, family);
            }
        }
    }

    private static void ReportFriendlyCurve(WalkContext ctx, string id, string message, SyntaxNode call, IMethodSymbol method)
    {
        if (method.Name != FriendlyNameMethod || Symbols.QualifiedName(method.ContainingType) != CurveType)
        {
            return;
        }

        if (call is InvocationExpressionSyntax { ArgumentList.Arguments: [var name] }
            && ctx.Model.GetConstantValue(name.Expression).Value is string friendly
            && SmallCurves.TryGetValue(friendly, out var bits))
        {
            ctx.ReportCustom(id, call, $"{message} {KeyDetail(EcFamily, bits, Thresholds.EcMinKeyBits)}");
        }
    }

    private static void ReportShort(WalkContext ctx, string id, string message, ExpressionSyntax size, (string Name, int Minimum) family)
    {
        if (ctx.Model.GetConstantValue(size).Value is int bits && bits < family.Minimum)
        {
            ctx.ReportCustom(id, size, $"{message} {KeyDetail(family.Name, bits, family.Minimum)}");
        }
    }

    private static string KeyDetail(string family, int bits, int minimum) =>
        string.Create(System.Globalization.CultureInfo.InvariantCulture, $"The {family} key of {bits} bits here is under the minimum of {minimum}.");

    private static (string Name, int Minimum)? Family(ITypeSymbol? type)
    {
        if (Symbols.Is(type, RsaType))
        {
            return (RsaFamily, Thresholds.RsaMinKeyBits);
        }

        if (Symbols.Is(type, DsaType))
        {
            return (DsaFamily, Thresholds.DsaMinKeyBits);
        }

        return Symbols.Is(type, EcType) ? (EcFamily, Thresholds.EcMinKeyBits) : null;
    }

    // The object a property assignment sets: the member access's receiver, or the object being initialized.
    private static SyntaxNode Receiver(AssignmentExpressionSyntax assignment) =>
        assignment switch
        {
            { Left: MemberAccessExpressionSyntax access } => access.Expression,
            { Parent: InitializerExpressionSyntax { Parent: BaseObjectCreationExpressionSyntax creation } } => creation,
            _ => assignment.Left,
        };

    // unpredictable-iv (D4, D5, D8): a fixed value (`FixedBytes.IsFixedValue`) set as `SymmetricAlgorithm.IV`
    // (initializers too), or passed as the `rgbIV` of `CreateEncryptor` or the `iv` of `EncryptCbc`, `EncryptCfb` and
    // their `Try` forms. The mode and the direction of an `IV` setter are not tracked; decryption calls and AEAD nonces
    // are not sinks. Finding on the value. The advice names `RandomNumberGenerator.GetBytes(16)` only where every target
    // has it (.NET 6, plan 40).
    public static void FixedIv(WalkContext ctx, string id)
    {
        var sinks = IvSetters(ctx).Concat(IvArguments(ctx)).ToHashSet();
        var message = TargetFrameworks.Allow(ctx, GetBytesApi) ? ctx.Message(id) : BeforeGetBytesIvMessage;
        foreach (var value in sinks.OrderBy(value => value.SpanStart))
        {
            if (FixedBytes.IsFixedValue(ctx, value, sinks))
            {
                ctx.ReportCustom(id, value, message);
            }
        }
    }

    // unique-aead-nonce (plan 35 D1, D2, D5): a fixed value (`FixedBytes.IsFixedValue`), or a readonly field generated
    // once (`FixedBytes.IsSetOnce`), passed as the `nonce` of `Encrypt`, either overload, on `AesGcm`, `AesCcm` or
    // `ChaCha20Poly1305`, or a local or parameter made before a loop and reused by every pass (`FixedBytes.IsReusedInLoop`,
    // plan 41 D5). A nonce written in the file (a counter, a fill) is neither; `Decrypt` is not a sink.
    // Finding on the value.
    public static void FixedNonce(WalkContext ctx, string id)
    {
        var sinks = NonceArguments(ctx).ToHashSet();
        foreach (var value in sinks.OrderBy(value => value.SpanStart))
        {
            if (NonceDetail(ctx, value, sinks) is { } detail)
            {
                ctx.Report(id, value, detail);
            }
        }
    }

    private static string? NonceDetail(WalkContext ctx, ExpressionSyntax value, IReadOnlySet<ExpressionSyntax> sinks)
    {
        if (FixedBytes.IsFixedValue(ctx, value, sinks))
        {
            return FixedNonceDetail;
        }

        if (FixedBytes.IsSetOnce(ctx, value, sinks))
        {
            return OnceNonceDetail;
        }

        return FixedBytes.IsReusedInLoop(ctx, value, sinks) ? LoopNonceDetail : null;
    }

    private static IEnumerable<ExpressionSyntax> NonceArguments(WalkContext ctx) =>
        ctx.Nodes(SyntaxKind.InvocationExpression)
            .Where(invocation => ctx.Model.GetSymbolInfo(invocation).Symbol is IMethodSymbol { Name: EncryptMethod } method
                && AeadTypes.Contains(Symbols.QualifiedName(method.ContainingType)))
            .Select(invocation => Argument(ctx.Model, invocation, NonceParameter))
            .OfType<ExpressionSyntax>();

    private static IEnumerable<ExpressionSyntax> IvSetters(WalkContext ctx) =>
        ctx.Nodes(SyntaxKind.SimpleAssignmentExpression).OfType<AssignmentExpressionSyntax>()
            .Where(assignment => ctx.Model.GetSymbolInfo(assignment.Left).Symbol is IPropertySymbol { Name: IvProperty } property
                && Symbols.Is(property.ContainingType, SymmetricType))
            .Select(assignment => assignment.Right);

    private static IEnumerable<ExpressionSyntax> IvArguments(WalkContext ctx)
    {
        foreach (var invocation in ctx.Nodes(SyntaxKind.InvocationExpression))
        {
            if (ctx.Model.GetSymbolInfo(invocation).Symbol is not IMethodSymbol method || !Symbols.Is(method.ContainingType, SymmetricType))
            {
                continue;
            }

            if (IvParameterOf(method.Name) is { } parameter && Argument(ctx.Model, invocation, parameter) is { } iv)
            {
                yield return iv;
            }
        }
    }

    private static string? IvParameterOf(string method) =>
        method switch
        {
            CreateEncryptorMethod => RgbIvParameter,
            _ when IvEncryptMethods.Contains(method) => IvParameter,
            _ => null,
        };

    // The expression names a static member of the type (the member named, when given).
    private static bool IsMember(SemanticModel model, ExpressionSyntax expression, string type, string? member = null) =>
        model.GetSymbolInfo(expression).Symbol is { ContainingType: { } owner } symbol
        && Symbols.QualifiedName(owner) == type
        && (member is null || symbol.Name == member);

    // The expression written for the named parameter of a call or creation, by name or position.
    public static ExpressionSyntax? Argument(SemanticModel model, SyntaxNode call, string parameter)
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
