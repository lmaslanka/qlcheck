// Copyright (c) qlcheck contributors.
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// A `paramName` literal that names a parameter in scope (plan 34, D7): `nameof` says the same and follows a rename.
// Literals elsewhere (keys, labels) are not judged, even when they equal a parameter's name.
internal static class PreferNameofPattern
{
    public static void Apply(WalkContext ctx, string id)
    {
        foreach (var literal in ParamNameArguments.Literals(ctx))
        {
            var text = literal.Token.ValueText;
            foreach (var (name, written) in ParamNameArguments.InScope(literal))
            {
                if (name == text)
                {
                    ctx.ReportWith(id, literal, $"nameof({written})");
                    break;
                }
            }
        }
    }
}
