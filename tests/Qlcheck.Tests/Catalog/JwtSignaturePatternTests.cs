using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class JwtSignaturePatternTests
{
    // Microsoft.IdentityModel.Tokens and System.IdentityModel.Tokens.Jwt, as far as the row reads them: the platform
    // references do not include them. Constants as SecurityAlgorithms 8.2.1 gives them.
    internal const string Stubs = """
        namespace Microsoft.IdentityModel.Tokens
        {
            using System.Collections.Generic;

            public abstract class SecurityKey { }

            public abstract class SecurityToken { }

            public static class SecurityAlgorithms
            {
                public const string None = "none";
                public const string HmacSha256 = "HS256";
                public const string RsaSha256 = "RS256";
                public const string RsaSha256Signature = "http://www.w3.org/2001/04/xmldsig-more#rsa-sha256";
                public const string EcdsaSha512 = "ES512";
            }

            public class SigningCredentials
            {
                public SigningCredentials(SecurityKey key, string algorithm) { }

                public SigningCredentials(SecurityKey key, string algorithm, string digest) { }
            }

            public class TokenValidationParameters
            {
                public bool RequireSignedTokens { get; set; } = true;

                public IEnumerable<string>? ValidAlgorithms { get; set; }
            }
        }

        namespace System.IdentityModel.Tokens.Jwt
        {
            using System.Collections.Generic;
            using System.Security.Claims;
            using Microsoft.IdentityModel.Tokens;

            public class JwtSecurityToken : SecurityToken
            {
                public JwtSecurityToken(string jwtEncodedString) { }

                public JwtSecurityToken(string? issuer = null, string? audience = null, IEnumerable<Claim>? claims = null, DateTime? notBefore = null, DateTime? expires = null, SigningCredentials? signingCredentials = null) { }
            }

            public class JwtSecurityTokenHandler
            {
                public string WriteToken(SecurityToken token) => string.Empty;

                public JwtSecurityToken ReadJwtToken(string token) => new(token);

                public ClaimsPrincipal ValidateToken(string token, TokenValidationParameters validationParameters, out SecurityToken validatedToken)
                {
                    validatedToken = new JwtSecurityToken(token);
                    return new ClaimsPrincipal();
                }
            }
        }
        """;

    private const string NoneDetail = "`none`";

    private const string UnsignedDetail = "without signing credentials";

    [Theory]
    [InlineData("var c = new SigningCredentials(key, SecurityAlgorithms.None);", "SecurityAlgorithms.None", NoneDetail)]
    [InlineData("var c = new SigningCredentials(key, \"None\");", "\"None\"", NoneDetail)]
    [InlineData("var c = new SigningCredentials(key, \"HS1\");", "\"HS1\"", "`HS1`")]
    [InlineData("var c = new SigningCredentials(key, \"hs256\", \"SHA256\");", "\"hs256\"", "`hs256`")]
    [InlineData("var c = new SigningCredentials(key, Weak);", "Weak)", NoneDetail)]
    [InlineData("SigningCredentials c = new(key, \"none\");", "\"none\"", NoneDetail)]
    [InlineData("var p = new TokenValidationParameters { ValidAlgorithms = [\"none\"] };", "\"none\"", NoneDetail)]
    [InlineData("tvp.ValidAlgorithms = new[] { SecurityAlgorithms.HmacSha256, \"RS1\" };", "\"RS1\"", "`RS1`")]
    [InlineData("tvp.ValidAlgorithms = new List<string> { \"none\" };", "\"none\"", NoneDetail)]
    [InlineData("tvp.RequireSignedTokens = false;", "false", "RequireSignedTokens")]
    [InlineData("var p = new TokenValidationParameters { RequireSignedTokens = false };", "false", "RequireSignedTokens")]
    [InlineData("var t = new JwtSecurityToken(issuer, audience, claims, expires: when);", "new JwtSecurityToken", UnsignedDetail)]
    [InlineData("var t = new JwtSecurityToken(issuer, audience, claims, expires: when, signingCredentials: null);", "new JwtSecurityToken", UnsignedDetail)]
    [InlineData("var c = new SigningCredentials(key, \"eddsa\");", "\"eddsa\"", "ES256-512 and EdDSA")]
    [InlineData("var c = new SigningCredentials(key, \"Ed25519\");", "\"Ed25519\"", "ES256-512 and EdDSA")]
    public void Apply_reports_a_jwt_that_can_be_forged(string statement, string reported, string detail)
    {
        var (source, findings) = Run(statement);

        var finding = Assert.Single(findings);
        Assert.Equal(MatchFixtures.ColumnOfLast(source, reported), finding.Column);
        Assert.Contains(detail, finding.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("var c = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);")]
    [InlineData("var c = new SigningCredentials(key, SecurityAlgorithms.RsaSha256Signature);")]
    [InlineData("var c = new SigningCredentials(key, SecurityAlgorithms.EcdsaSha512);")]
    [InlineData("var c = new SigningCredentials(key, configured);")]
    [InlineData("tvp.ValidAlgorithms = [SecurityAlgorithms.HmacSha256, SecurityAlgorithms.RsaSha256];")]
    [InlineData("tvp.ValidAlgorithms = new[] { configured };")]
    [InlineData("tvp.RequireSignedTokens = true;")]
    [InlineData("var t = new JwtSecurityToken(issuer, audience, claims, expires: when, signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));")]
    [InlineData("var t = new JwtSecurityToken(jwt);")]
    [InlineData("var s = new JwtSecurityTokenHandler().WriteToken(token);")]
    [InlineData("var t = new JwtSecurityTokenHandler().ReadJwtToken(jwt);")]
    [InlineData("var p = new JwtSecurityTokenHandler().ValidateToken(jwt, tvp, out _);")]
    [InlineData("var h = new JwtSecurityTokenHandler();")]
    [InlineData("var c = new Sample.SigningCredentials(key, \"none\");")]
    [InlineData("var c = new SigningCredentials(key, \"EdDSA\");")]
    [InlineData("tvp.ValidAlgorithms = [\"EdDSA\", \"ES256\"];")]
    public void Apply_skips_strong_unknown_and_handler_calls(string statement)
    {
        Assert.Empty(Run(statement).Findings);
    }

    private static (string Source, IReadOnlyList<Finding> Findings) Run(string statement)
    {
        var source = $$"""
            using System;
            using System.Collections.Generic;
            using System.IdentityModel.Tokens.Jwt;
            using System.Security.Claims;
            using Microsoft.IdentityModel.Tokens;

            {{Stubs}}

            namespace Sample
            {
                class SigningCredentials
                {
                    public SigningCredentials(object key, string algorithm) { }
                }
            }

            class Issuer
            {
                private const string Weak = "none";

                void M(SecurityKey key, string configured, string issuer, string audience, IEnumerable<Claim> claims, DateTime when, string jwt, JwtSecurityToken token, TokenValidationParameters tvp)
                {
                    {{statement}}
                }
            }
            """;
        var ctx = MatchFixtures.Context(source);
        JwtSignaturePattern.Apply(ctx, MatchFixtures.Id);
        return (source, ctx.Findings);
    }
}
