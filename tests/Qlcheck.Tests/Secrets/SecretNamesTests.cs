using Qlcheck.Secrets;

namespace Qlcheck.Tests;

public class SecretNamesTests
{
    [Theory]
    [InlineData("password", "Password")]
    [InlineData("DbPassword", "Password")]
    [InlineData("DB_PASSWORD", "Password")]
    [InlineData("smtp-pwd", "Password")]
    [InlineData("Credentials", "Password")]
    [InlineData("ApiKey", "Secret")]
    [InlineData("API_KEY", "Secret")]
    [InlineData("APIKey", "Secret")]
    [InlineData("clientSecret", "Secret")]
    [InlineData("AccessToken", "Secret")]
    [InlineData("SigningKey", "Secret")]
    [InlineData("Token", "Secret")]
    [InlineData("PasswordPolicy", "None")]
    [InlineData("PasswordLength", "None")]
    [InlineData("TokenTypeName", "None")]
    [InlineData("ApiKeyHeader", "None")]
    [InlineData("PasswordResetUrl", "None")]
    [InlineData("JwtSecurityTokenHandlerTypeName", "None")]
    [InlineData("TokenCacheKey", "None")]
    [InlineData("PasswordKey", "None")]
    [InlineData("MonkeyName", "None")]
    [InlineData("Keyboard", "None")]
    [InlineData("user", "None")]
    [InlineData(null, "None")]
    public void Classify_reads_the_words_of_a_name(string? name, string expected)
    {
        Assert.Equal(expected, SecretNames.Classify(name).ToString());
    }

    [Theory]
    [InlineData("getHTTPResponseCode", new[] { "get", "http", "response", "code" })]
    [InlineData("Jwt__Signing_key", new[] { "jwt", "signing", "key" })]
    [InlineData("OAuth2Token", new[] { "o", "auth", "2", "token" })]
    [InlineData("ConnectionStrings:Default", new[] { "connection", "strings", "default" })]
    public void Words_split_every_naming_style(string name, string[] expected)
    {
        Assert.Equal(expected, SecretNames.Words(name));
    }

    [Theory]
    [InlineData("Jwt:Key", true)]
    [InlineData("JwtSettings:IssuerSigningKey", true)]
    [InlineData("Authentication:JwtBearer:Secret", true)]
    [InlineData("Jwt__SigningKey", true)]
    [InlineData("Jwt:Issuer", false)]
    [InlineData("Key", false)]
    [InlineData(null, false)]
    public void IsJwtKeyPath_needs_a_jwt_section_and_a_key_name(string? keyPath, bool expected)
    {
        Assert.Equal(expected, SecretNames.IsJwtKeyPath(keyPath));
    }

    [Theory]
    [InlineData("ConnectionStrings:Default", "Default")]
    [InlineData("Smtp__Password", "Password")]
    [InlineData("password", "password")]
    public void LastSegment_is_the_name_a_value_is_stored_under(string keyPath, string expected)
    {
        Assert.Equal(expected, SecretNames.LastSegment(keyPath));
    }

    [Theory]
    [InlineData("Password", true)]
    [InlineData("PasswordHash", true)]
    [InlineData("Pwd", true)]
    [InlineData("UserCredentials", true)]
    [InlineData("PassportNumber", false)]
    [InlineData("Token", false)]
    [InlineData(null, false)]
    public void HasPasswordWord_ignores_the_about_a_password_exclusion(string? name, bool expected)
    {
        Assert.Equal(expected, SecretNames.HasPasswordWord(name));
    }

    [Theory]
    [InlineData("resetToken")]
    [InlineData("GenerateSalt")]
    [InlineData("nonce")]
    [InlineData("otp")]
    [InlineData("sessionId")]
    [InlineData("encryptionKey")]
    [InlineData("verificationCode")]
    [InlineData("apiKey")]
    [InlineData("password")]
    [InlineData("CreateOtp")]
    [InlineData("hmacKey")]
    [InlineData("iv")]
    [InlineData("userPin")]
    [InlineData("csrf")]
    [InlineData("mfaCode")]
    [InlineData("GenerateTokenAsync")]
    [InlineData("CreateOtpAsync")]
    public void IsUnguessable_is_true_for_a_value_that_must_not_be_guessed(string name)
    {
        Assert.True(SecretNames.IsUnguessable(name));
    }

    [Theory]
    [InlineData("tokenLength")]
    [InlineData("saltSize")]
    [InlineData("tokenSize")]
    [InlineData("cacheKey")]
    [InlineData("statusCode")]
    [InlineData("colorCode")]
    [InlineData("delay")]
    [InlineData("dice")]
    [InlineData("id")]
    [InlineData("userId")]
    [InlineData("key")]
    [InlineData("code")]
    [InlineData(null)]
    public void IsUnguessable_is_false_for_other_names(string? name)
    {
        Assert.False(SecretNames.IsUnguessable(name));
    }

    // Plan 41 D2, D4: a time last word names a delay around a token, not the token; a trailing Async is dropped first.
    [Theory]
    [InlineData("GetTokenExpiryJitter")]
    [InlineData("TokenRefreshDelay")]
    [InlineData("tokenTimeout")]
    [InlineData("tokenRetryBackoff")]
    [InlineData("GetTokenLengthAsync")]
    [InlineData("tokenJitterMs")]
    public void IsUnguessable_is_false_for_a_time_name_or_an_about_name_before_async(string name)
    {
        Assert.False(SecretNames.IsUnguessable(name));
    }

    [Theory]
    [InlineData("delay", true)]
    [InlineData("millisecondsTimeout", true)]
    [InlineData("dueTime", true)]
    [InlineData("tokenJitterMs", true)]
    [InlineData("token", false)]
    [InlineData("timestamp", false)]
    [InlineData(null, false)]
    public void IsTimeName_reads_the_last_word(string? name, bool expected)
    {
        Assert.Equal(expected, SecretNames.IsTimeName(name));
    }
}
