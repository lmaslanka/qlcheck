// Copyright (c) qlcheck contributors.
namespace Qlcheck.Network;

// The Content-Security-Policy judgment every Language shares (plan 30 D15, moved by plan 42 D4): a policy whose
// effective script directive (`script-src`, else `default-src`) has `'unsafe-eval'`, a bare `*`, or `'unsafe-inline'`
// without a nonce, hash or `'strict-dynamic'`. A policy with neither directive is not judged. String-only (L10); each
// Language finds the header and its value in its own syntax.
internal static class ContentSecurityPolicy
{
    private const string ScriptSource = "script-src";

    private const string DefaultSource = "default-src";

    private const string UnsafeEval = "'unsafe-eval'";

    private const string UnsafeInline = "'unsafe-inline'";

    private const string AnySource = "*";

    private static readonly string[] InlineAllowances = ["'nonce-", "'sha256-", "'sha384-", "'sha512-", "'strict-dynamic'"];

    public static bool IsPermissive(string policy)
    {
        var directives = policy.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(directive => directive.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .Where(tokens => tokens.Length > 0)
            .ToList();
        var script = directives.Find(tokens => tokens[0].Equals(ScriptSource, StringComparison.OrdinalIgnoreCase))
            ?? directives.Find(tokens => tokens[0].Equals(DefaultSource, StringComparison.OrdinalIgnoreCase));
        if (script is null)
        {
            return false;
        }

        var sources = script.Skip(1).ToList();
        return sources.Contains(UnsafeEval, StringComparer.OrdinalIgnoreCase)
            || sources.Contains(AnySource)
            || (sources.Contains(UnsafeInline, StringComparer.OrdinalIgnoreCase) && !sources.Exists(IsInlineAllowance));
    }

    private static bool IsInlineAllowance(string source) =>
        Array.Exists(InlineAllowances, allowance => source.StartsWith(allowance, StringComparison.OrdinalIgnoreCase));
}
