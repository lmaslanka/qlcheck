// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// The `[Flags]` enum rows (plan 23). flags-initialized (Syntax): a member without a value after the first, which gets
// the previous value plus one instead of a new bit; the first one is 0, a correct `None` (D2). Generated files are
// skipped.
internal static class FlagsPatterns
{
    private const string FlagsName = "Flags";

    public static void Initialized(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var node in ctx.Nodes(SyntaxKind.EnumDeclaration))
        {
            if (!Shapes.HasAttribute(node, FlagsName))
            {
                continue;
            }

            foreach (var member in ((EnumDeclarationSyntax)node).Members.Skip(1).Where(member => member.EqualsValue is null))
            {
                ctx.Report(id, member.Identifier);
            }
        }
    }
}
