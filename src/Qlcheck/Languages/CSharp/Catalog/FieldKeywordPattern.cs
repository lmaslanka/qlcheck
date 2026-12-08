// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Qlcheck.Languages.CSharp.Catalog;

// escape-field-keyword (plan 23): since C# 14, `field` in a property accessor is the backing field. Reported where a
// member, local or parameter named `field` is in scope, the symbol the same text meant before (the compiler's CS9258
// cases); `this.field` and `@field` parse as names and keep the old meaning. In a C# 13 project `field` is a name, so
// nothing is found. Files with compile errors are judged (the local and lambda-parameter shapes are CS9273 errors).
// Generated files are skipped. Finding on the `field` token, replacement `@field` (D1); the detail names the symbol.
internal static class FieldKeywordPattern
{
    private const string FieldName = "field";

    private const string Escaped = "@field";

    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var node in ctx.Nodes(SyntaxKind.FieldExpression))
        {
            var keyword = ((FieldExpressionSyntax)node).Token;
            if (ctx.Model.LookupSymbols(keyword.SpanStart, name: FieldName).FirstOrDefault() is { } meant)
            {
                ctx.ReportCustom(id, keyword, $"{ctx.Message(id)} Before C# 14 it was {Describe(meant)}.", Escaped);
            }
        }
    }

    private static string Describe(ISymbol symbol) =>
        symbol switch
        {
            ILocalSymbol => $"the local `{symbol.Name}`",
            IParameterSymbol => $"the parameter `{symbol.Name}`",
            _ => $"the {symbol.Kind.ToString().ToLowerInvariant()} `{symbol.ContainingType.Name}.{symbol.Name}`",
        };
}
