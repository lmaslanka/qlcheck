// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;
using Qlcheck.Network;

namespace Qlcheck.Languages.CSharp.Catalog;

// restrictive-csp (plan 30, D15, D16): a Content-Security-Policy value set on an `IHeaderDictionary` (found by
// `HeaderWrites`: the indexer, `Append`, `Add` or `TryAdd` with the header's name as a constant or
// `HeaderNames.ContentSecurityPolicy`, or the `ContentSecurityPolicy` property) that
// `ContentSecurityPolicy.IsPermissive` judges permissive (its effective script directive has `'unsafe-eval'`, a bare
// `*`, or `'unsafe-inline'` without a nonce, hash or `'strict-dynamic'`; plan 42 moved the judgment to
// Qlcheck.Network). The value is a constant, or an interpolated string read as its text with each hole as an opaque
// token. The report-only header and unknown values are not judged. Test files and generated code are skipped (D1).
// Finding on the value.
internal static class RestrictiveCspPattern
{
    private const string HeaderName = "Content-Security-Policy";

    private const string PolicyProperty = "ContentSecurityPolicy";

    private const string Hole = "HOLE";

    public static void Apply(WalkContext ctx, string id)
    {
        if (SecurityFiles.IsSkipped(ctx))
        {
            return;
        }

        foreach (var (_, value) in HeaderWrites.Values(ctx, HeaderName, PolicyProperty))
        {
            if (Text(ctx.Model, value) is { } policy && ContentSecurityPolicy.IsPermissive(policy))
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
}
