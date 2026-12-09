// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// no-backslash-route (plan 29, D2): a route template (`RouteTemplates`) with a `\` outside its `{...}` parameter
// segments; inside braces it belongs to a constraint (`{id:regex(^\\d+$)}`). Finding on the template expression;
// when it is a regular or verbatim string literal, the replacement is that literal with those backslashes as `/`.
internal static class BackslashRoutePattern
{
    private const char Backslash = '\\';

    private const char Slash = '/';

    private const string VerbatimPrefix = "@\"";

    private const string Quote = "\"";

    private const string DoubledQuote = "\"\"";

    public static void Apply(WalkContext ctx, string id)
    {
        foreach (var template in RouteTemplates.Of(ctx))
        {
            var fixedValue = Slashed(template.Value);
            if (fixedValue != template.Value)
            {
                ctx.ReportWith(id, template.Expression, Replacement(template.Expression, fixedValue));
            }
        }
    }

    // The value with every backslash outside braces turned into a slash.
    private static string Slashed(string value)
    {
        var characters = value.ToCharArray();
        var depth = 0;
        for (var index = 0; index < characters.Length; index++)
        {
            depth += characters[index] switch
            {
                '{' => 1,
                '}' => depth > 0 ? -1 : 0,
                _ => 0,
            };
            if (depth == 0 && characters[index] == Backslash)
            {
                characters[index] = Slash;
            }
        }

        return new string(characters);
    }

    private static string? Replacement(ExpressionSyntax expression, string value)
    {
        if (expression is not LiteralExpressionSyntax { Token: var token } || !token.IsKind(SyntaxKind.StringLiteralToken))
        {
            return null;
        }

        return token.Text.StartsWith(VerbatimPrefix, StringComparison.Ordinal)
            ? $"{VerbatimPrefix}{value.Replace(Quote, DoubledQuote, StringComparison.Ordinal)}{Quote}"
            : SymbolDisplay.FormatLiteral(value, quote: true);
    }
}
