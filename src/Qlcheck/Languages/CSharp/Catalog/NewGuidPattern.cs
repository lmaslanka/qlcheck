// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// no-new-guid (plan 24b): `new Guid()` or a target-typed `new()` of `System.Guid` with no arguments, which is
// `Guid.Empty`. Generated files are skipped. Finding on the creation; no replacement (`NewGuid()` or `Empty` is the
// author's call).
internal static class NewGuidPattern
{
    private const string GuidType = "System.Guid";

    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var node in ctx.Nodes(SyntaxKind.ObjectCreationExpression).Concat(ctx.Nodes(SyntaxKind.ImplicitObjectCreationExpression)))
        {
            if (node is BaseObjectCreationExpressionSyntax { Initializer: null } creation
                && (creation.ArgumentList?.Arguments.Count ?? 0) == 0
                && ctx.Model.GetTypeInfo(node).Type is { } type
                && Symbols.QualifiedName(type) == GuidType)
            {
                ctx.Report(id, node);
            }
        }
    }
}
