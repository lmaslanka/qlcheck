// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// Like IDE0052: a private field that nothing reads, in any part of its type (plan 12). Assignments, `out` arguments
// and increments or compound assignments used as statements only write it. Fields with attributes, fields of
// disposable types (kept to stay alive, like a timer) and fields of types with an explicit layout are skipped.
internal static class UnreadPrivateFieldPattern
{
    private const string DisposableName = "System.IDisposable";

    private const string StructLayoutName = "System.Runtime.InteropServices.StructLayoutAttribute";

    public static void Apply(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.FieldDeclaration))
        {
            var field = (FieldDeclarationSyntax)node;
            if (field.AttributeLists.Count > 0 || field.Modifiers.Any(SyntaxKind.ConstKeyword))
            {
                continue;
            }

            foreach (var variable in field.Declaration.Variables)
            {
                if (ctx.Model.GetDeclaredSymbol(variable) is IFieldSymbol { DeclaredAccessibility: Accessibility.Private } symbol
                    && !Symbols.Is(symbol.Type, DisposableName)
                    && !HasExplicitLayout(symbol.ContainingType)
                    && !IsRead(ctx, symbol))
                {
                    ctx.Report(id, variable.Identifier, "Nothing reads it; remove it and its assignments.");
                }
            }
        }
    }

    private static bool HasExplicitLayout(INamedTypeSymbol type) =>
        type.GetAttributes().Any(attribute => attribute.AttributeClass is { } layout && Symbols.QualifiedName(layout) == StructLayoutName);

    // Assignments, `out` arguments and statement-level updates only write it (`MemberReferences`).
    private static bool IsRead(WalkContext ctx, IFieldSymbol field) =>
        MemberReferences.Of(field, ctx.Model.Compilation, ctx.Model)
            .Any(reference => reference.Kind is not (MemberReferenceKind.Write or MemberReferenceKind.Out or MemberReferenceKind.StatementUpdate));
}
