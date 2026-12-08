// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// The `[ThreadStatic]` rows (plan 22). thread-static-on-static: the attribute on an instance field, where the runtime
// ignores it. Both skip generated files (D15).
internal static class ThreadStaticPatterns
{
    private const string ThreadStatic = "ThreadStatic";

    public static void OnInstance(WalkContext ctx, string id)
    {
        foreach (var (field, attribute) in ThreadStaticFields(ctx))
        {
            if (!field.Modifiers.Any(modifier => modifier.Kind() is SyntaxKind.StaticKeyword or SyntaxKind.ConstKeyword))
            {
                ctx.Report(id, attribute);
            }
        }
    }

    private static IEnumerable<(FieldDeclarationSyntax Field, AttributeSyntax Attribute)> ThreadStaticFields(WalkContext ctx)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            yield break;
        }

        foreach (var node in ctx.Nodes(SyntaxKind.FieldDeclaration))
        {
            if (Shapes.AttributeNamed(node, ThreadStatic) is { } attribute)
            {
                yield return ((FieldDeclarationSyntax)node, attribute);
            }
        }
    }
}
