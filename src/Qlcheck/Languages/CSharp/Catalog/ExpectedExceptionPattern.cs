// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis.CSharp;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// no-expected-exception (plan 22): MSTest's `[ExpectedException]` or any `ExpectedExceptionBaseAttribute` subclass,
// and NUnit 2's `[ExpectedException]`, by symbol (D11). Any file: the symbol already proves it is test code.
// Generated files are skipped (D15). Finding on the attribute.
internal static class ExpectedExceptionPattern
{
    private const string MsTestBase = "Microsoft.VisualStudio.TestTools.UnitTesting.ExpectedExceptionBaseAttribute";

    private const string NUnitAttribute = "NUnit.Framework.ExpectedExceptionAttribute";

    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var attribute in ctx.Nodes(SyntaxKind.Attribute))
        {
            var type = Symbols.SymbolOf(ctx, attribute)?.ContainingType;
            if (Symbols.Is(type, MsTestBase) || (type is not null && Symbols.QualifiedName(type) == NUnitAttribute))
            {
                ctx.Report(id, attribute);
            }
        }
    }
}
