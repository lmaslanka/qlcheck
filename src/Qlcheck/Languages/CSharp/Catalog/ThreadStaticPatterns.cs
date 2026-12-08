// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// The `[ThreadStatic]` rows (plan 22). thread-static-on-static: the attribute on an instance field, where the runtime
// ignores it. no-thread-static-initializer: an initializer on a static one, which runs on the first thread only.
// An instance field with an initializer gets only the first. Both skip generated files (D15).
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

    public static void Initializer(WalkContext ctx, string id)
    {
        foreach (var (field, _) in ThreadStaticFields(ctx))
        {
            if (!field.Modifiers.Any(SyntaxKind.StaticKeyword))
            {
                continue;
            }

            foreach (var variable in field.Declaration.Variables)
            {
                if (variable.Initializer is { } initializer)
                {
                    ctx.Report(id, initializer);
                }
            }
        }
    }

    // static-field-inline-init leaves these fields alone: their fix is to drop the initializer (D14).
    public static bool IsThreadStatic(SyntaxNode field) => Shapes.HasAttribute(field, ThreadStatic);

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
