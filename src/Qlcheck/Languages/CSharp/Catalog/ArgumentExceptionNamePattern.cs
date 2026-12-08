// Copyright (c) qlcheck contributors.
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// argument-exception-name (plan 28, D3, D4): a `paramName` literal (`ParamNameArguments.Literals`) that names no
// parameter in scope (`ParamNameArguments.InScope`): the complement of prefer-nameof on the same sites. A dotted or
// indexed name (`"options.Url"`, `"items[0]"`) counts as naming its first part. Generated files are skipped. Finding
// on the literal; no replacement.
internal static class ArgumentExceptionNamePattern
{
    private static readonly char[] PartSeparators = ['.', '['];

    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var literal in ParamNameArguments.Literals(ctx))
        {
            var text = literal.Token.ValueText;
            var cut = text.IndexOfAny(PartSeparators);
            var head = cut < 0 ? text : text[..cut];
            if (!ParamNameArguments.InScope(literal).Any(parameter => parameter.Name == head))
            {
                ctx.Report(id, literal);
            }
        }
    }
}
