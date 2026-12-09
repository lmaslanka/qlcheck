// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// restrictive-csp (plan 30, D15, D16): a Content-Security-Policy value set on an `IHeaderDictionary` (the indexer,
// `Append`, `Add` or `TryAdd` with the header's name as a constant or `HeaderNames.ContentSecurityPolicy`, or the
// `ContentSecurityPolicy` property) whose effective script directive (`script-src`, else `default-src`) has
// `'unsafe-eval'`, a bare `*`, or `'unsafe-inline'` without a nonce, hash or `'strict-dynamic'`. The value is a
// constant, or an interpolated string read as its text with each hole as an opaque token. The report-only header and
// unknown values are not judged. Test files and generated code are skipped (D1). Finding on the value.
internal static class RestrictiveCspPattern
{
    private const string HeadersType = "Microsoft.AspNetCore.Http.IHeaderDictionary";

    private const string HeaderNamesType = "Microsoft.Net.Http.Headers.HeaderNames";

    private const string HeaderName = "Content-Security-Policy";

    private const string PolicyProperty = "ContentSecurityPolicy";

    private const string Hole = "HOLE";

    private const string ScriptSource = "script-src";

    private const string DefaultSource = "default-src";

    private const string UnsafeEval = "'unsafe-eval'";

    private const string UnsafeInline = "'unsafe-inline'";

    private const string AnySource = "*";

    private static readonly HashSet<string> AddMethods = new(StringComparer.Ordinal) { "Append", "Add", "TryAdd" };

    private static readonly string[] InlineAllowances = ["'nonce-", "'sha256-", "'sha384-", "'sha512-", "'strict-dynamic'"];

    public static void Apply(WalkContext ctx, string id)
    {
        if (SecurityFiles.IsSkipped(ctx))
        {
            return;
        }

        foreach (var value in Values(ctx))
        {
            if (Text(ctx.Model, value) is { } policy && IsPermissive(policy))
            {
                ctx.Report(id, value);
            }
        }
    }

    // The values set as the policy header.
    private static IEnumerable<ExpressionSyntax> Values(WalkContext ctx)
    {
        foreach (var assignment in ctx.Nodes(SyntaxKind.SimpleAssignmentExpression).OfType<AssignmentExpressionSyntax>())
        {
            var isPolicy = assignment.Left switch
            {
                ElementAccessExpressionSyntax { Expression: var headers, ArgumentList.Arguments: [var key] } => IsHeaders(ctx.Model, headers) && IsPolicyName(ctx.Model, key.Expression),
                _ => ctx.Model.GetSymbolInfo(assignment.Left).Symbol is IPropertySymbol { Name: PolicyProperty, ContainingType: var owner } && Symbols.Is(owner, HeadersType),
            };
            if (isPolicy)
            {
                yield return assignment.Right;
            }
        }

        foreach (var invocation in ctx.Nodes(SyntaxKind.InvocationExpression).OfType<InvocationExpressionSyntax>())
        {
            if (invocation is { Expression: MemberAccessExpressionSyntax { Expression: var headers, Name.Identifier.ValueText: var method }, ArgumentList.Arguments: [var key, var value] }
                && AddMethods.Contains(method)
                && IsHeaders(ctx.Model, headers)
                && IsPolicyName(ctx.Model, key.Expression))
            {
                yield return value.Expression;
            }
        }
    }

    private static bool IsHeaders(SemanticModel model, ExpressionSyntax expression) => Symbols.Is(model.GetTypeInfo(expression).Type, HeadersType);

    private static bool IsPolicyName(SemanticModel model, ExpressionSyntax key) =>
        model.GetConstantValue(key).Value is string name
            ? name.Equals(HeaderName, StringComparison.OrdinalIgnoreCase)
            : model.GetSymbolInfo(key).Symbol is IFieldSymbol { Name: PolicyProperty, ContainingType: var type } && Symbols.QualifiedName(type) == HeaderNamesType;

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
