using Qlcheck.Network;

namespace Qlcheck.Tests;

// The shared Content-Security-Policy judgment (plan 42 D4): the effective script directive allows any source, eval,
// or inline script without a nonce, hash or `'strict-dynamic'`.
public sealed class ContentSecurityPolicyTests
{
    [Theory]
    [InlineData("default-src *")]
    [InlineData("default-src 'self'; script-src 'self' 'unsafe-eval'")]
    [InlineData("script-src 'unsafe-inline'")]
    [InlineData("default-src * 'unsafe-inline'")]
    public void IsPermissive_reports_any_source_eval_and_bare_inline(string policy)
    {
        Assert.True(ContentSecurityPolicy.IsPermissive(policy));
    }

    [Theory]
    [InlineData("script-src 'self' 'unsafe-inline' 'nonce-r4nd0m'")]
    [InlineData("script-src 'self' 'unsafe-inline' 'sha256-abc='")]
    [InlineData("script-src 'unsafe-inline' 'strict-dynamic'")]
    [InlineData("default-src *; script-src 'self'")]
    [InlineData("default-src 'self'")]
    [InlineData("img-src *")]
    public void IsPermissive_is_false_for_allowed_inline_a_tight_script_directive_and_no_script_directive(string policy)
    {
        Assert.False(ContentSecurityPolicy.IsPermissive(policy));
    }
}
