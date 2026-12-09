// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// restrictive-csp (plan 30, D15, D16): a Content-Security-Policy value set on an `IHeaderDictionary` (found by
// `HeaderWrites`: the indexer, `Append`, `Add` or `TryAdd` with the header's name as a constant or
// `HeaderNames.ContentSecurityPolicy`, or the `ContentSecurityPolicy` property) whose effective script directive
// (`script-src`, else `default-src`) has `'unsafe-eval'`, a bare `*`, or `'unsafe-inline'` without a nonce, hash or
// `'strict-dynamic'`. The value is a constant, or an interpolated string read as its text with each hole as an opaque
// token. The report-only header and unknown values are not judged. Test files and generated code are skipped (D1).
// Finding on the value.
internal static class RestrictiveCspPattern
{
    private const string HeaderName = "Content-Security-Policy";

    private const string PolicyProperty = "ContentSecurityPolicy";

    private const string Hole = "HOLE";

    private const string ScriptSource = "script-src";

    private const string DefaultSource = "default-src";

    private const string UnsafeEval = "'unsafe-eval'";

    private const string UnsafeInline = "'unsafe-inline'";

    private const string AnySource = "*";

    private static readonly string[] InlineAllowances = ["'nonce-", "'sha256-", "'sha384-", "'sha512-", "'strict-dynamic'"];

    public static void Apply(WalkContext ctx, string id)
    {
        if (SecurityFiles.IsSkipped(ctx))
        {
            return;
        }

        foreach (var (_, value) in HeaderWrites.Values(ctx, HeaderName, PolicyProperty))
        {
            if (Text(ctx.Model, value) is { } policy && IsPermissive(policy))
            {
                ctx.Report(id, value);
            }
        }
    }

    private static string? Text(SemanticModel model, ExpressionSyntax value) =>
        value is InterpolatedStringExpressionSyntax interpolated
            ? string.Concat(interpolated.Contents.Select(PartText))
            : model.GetConstantValue(value).Value as string;

    // A text part as written; an interpolation hole as an opaque token.
    private static string PartText(InterpolatedStringContentSyntax content) =>
        content is InterpolatedStringTextSyntax text ? text.TextToken.ValueText : Hole;

    private static bool IsPermissive(string policy)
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
