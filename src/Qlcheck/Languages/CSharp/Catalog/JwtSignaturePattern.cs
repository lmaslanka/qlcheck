// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// jwt-strong-signature (plan 35 D9-D11): a JWT that can be forged, with types by qualified name:
// - a constant algorithm outside the JWA SHA-2 set and `EdDSA` (`none` has its own detail), as the `algorithm` of a
//   `SigningCredentials` constructor or an element of `TokenValidationParameters.ValidAlgorithms`;
// - `TokenValidationParameters.RequireSignedTokens` set to a constant `false`;
// - `new JwtSecurityToken(...)` on an overload with `signingCredentials`, omitted or a constant `null`.
// A non-constant algorithm, handler calls, key sizes and validator delegates are not judged. Finding on the
// algorithm, the `false` or the creation.
internal static class JwtSignaturePattern
{
    private const string SigningCredentialsType = "Microsoft.IdentityModel.Tokens.SigningCredentials";

    private const string ValidationType = "Microsoft.IdentityModel.Tokens.TokenValidationParameters";

    private const string JwtTokenType = "System.IdentityModel.Tokens.Jwt.JwtSecurityToken";

    private const string AlgorithmParameter = "algorithm";

    private const string SigningCredentialsParameter = "signingCredentials";

    private const string ValidAlgorithmsProperty = "ValidAlgorithms";

    private const string RequireSignedProperty = "RequireSignedTokens";

    private const string NoneAlgorithm = "none";

    private const string NoneDetail = "The algorithm here is `none`: the token is not signed.";

    private const string UnsignedAcceptedDetail = "`RequireSignedTokens = false` here accepts unsigned tokens.";

    private const string UnsignedIssuedDetail = "This token is created without signing credentials.";

    // The JWA SHA-2 signature algorithms and their XML-DSig URIs, and RFC 8037's `EdDSA` (plan 41 D8).
    private static readonly HashSet<string> StrongAlgorithms = new(StringComparer.Ordinal)
    {
        "HS256", "HS384", "HS512", "RS256", "RS384", "RS512", "PS256", "PS384", "PS512", "ES256", "ES384", "ES512", "EdDSA",
        "http://www.w3.org/2001/04/xmldsig-more#hmac-sha256",
        "http://www.w3.org/2001/04/xmldsig-more#hmac-sha384",
        "http://www.w3.org/2001/04/xmldsig-more#hmac-sha512",
        "http://www.w3.org/2001/04/xmldsig-more#rsa-sha256",
        "http://www.w3.org/2001/04/xmldsig-more#rsa-sha384",
        "http://www.w3.org/2001/04/xmldsig-more#rsa-sha512",
        "http://www.w3.org/2007/05/xmldsig-more#sha256-rsa-MGF1",
        "http://www.w3.org/2007/05/xmldsig-more#sha384-rsa-MGF1",
        "http://www.w3.org/2007/05/xmldsig-more#sha512-rsa-MGF1",
        "http://www.w3.org/2001/04/xmldsig-more#ecdsa-sha256",
        "http://www.w3.org/2001/04/xmldsig-more#ecdsa-sha384",
        "http://www.w3.org/2001/04/xmldsig-more#ecdsa-sha512",
    };

    public static void Apply(WalkContext ctx, string id)
    {
        foreach (var creation in ctx.Nodes(SyntaxKind.ObjectCreationExpression).Concat(ctx.Nodes(SyntaxKind.ImplicitObjectCreationExpression)))
        {
            if (ctx.Model.GetOperation(creation) is IObjectCreationOperation { Constructor: { } constructor } operation)
            {
                JudgeCreation(ctx, id, creation, constructor.ContainingType, operation);
            }
        }

        foreach (var assignment in ctx.Nodes(SyntaxKind.SimpleAssignmentExpression).OfType<AssignmentExpressionSyntax>())
        {
            if (ctx.Model.GetSymbolInfo(assignment.Left).Symbol is IPropertySymbol property && Symbols.Is(property.ContainingType, ValidationType))
            {
                JudgeValidation(ctx, id, property.Name, assignment.Right);
            }
        }
    }

    private static void JudgeCreation(WalkContext ctx, string id, SyntaxNode creation, INamedTypeSymbol type, IObjectCreationOperation operation)
    {
        if (Symbols.Is(type, SigningCredentialsType))
        {
            if (CryptoPatterns.Argument(ctx.Model, creation, AlgorithmParameter) is { } algorithm)
            {
                ReportWeak(ctx, id, algorithm);
            }

            return;
        }

        if (Symbols.Is(type, JwtTokenType) && IsUnsigned(ctx.Model, operation))
        {
            ctx.Report(id, creation, UnsignedIssuedDetail);
        }
    }

    private static void JudgeValidation(WalkContext ctx, string id, string property, ExpressionSyntax value)
    {
        if (property == ValidAlgorithmsProperty)
        {
            foreach (var element in Elements(value))
            {
                ReportWeak(ctx, id, element);
            }

            return;
        }

        if (property == RequireSignedProperty && ctx.Model.GetConstantValue(value).Value is false)
        {
            ctx.Report(id, value, UnsignedAcceptedDetail);
        }
    }

    private static void ReportWeak(WalkContext ctx, string id, ExpressionSyntax expression)
    {
        if (ctx.Model.GetConstantValue(expression).Value is not string algorithm || StrongAlgorithms.Contains(algorithm))
        {
            return;
        }

        var detail = string.Equals(algorithm, NoneAlgorithm, StringComparison.OrdinalIgnoreCase)
            ? NoneDetail
            : $"The algorithm `{algorithm}` here is outside HS256-512, RS256-512, PS256-512, ES256-512 and EdDSA.";
        ctx.Report(id, expression, detail);
    }

    // The overload takes signing credentials and gets none: the argument is omitted or a constant null.
    private static bool IsUnsigned(SemanticModel model, IObjectCreationOperation operation) =>
        operation.Arguments.FirstOrDefault(argument => argument.Parameter?.Name == SigningCredentialsParameter) is { } credentials
        && (credentials.ArgumentKind == ArgumentKind.DefaultValue
            || (credentials.Syntax is ArgumentSyntax argument && model.GetConstantValue(argument.Expression) is { HasValue: true, Value: null }));

    // The elements of an array, collection expression or collection initializer.
    private static IEnumerable<ExpressionSyntax> Elements(ExpressionSyntax value) =>
        value switch
        {
            ArrayCreationExpressionSyntax { Initializer: { } initializer } => initializer.Expressions,
            ImplicitArrayCreationExpressionSyntax array => array.Initializer.Expressions,
            CollectionExpressionSyntax collection => collection.Elements.OfType<ExpressionElementSyntax>().Select(element => element.Expression),
            BaseObjectCreationExpressionSyntax { Initializer: { } initializer } when initializer.IsKind(SyntaxKind.CollectionInitializerExpression) => initializer.Expressions,
            _ => [],
        };
}
