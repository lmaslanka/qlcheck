// Copyright (c) qlcheck contributors.
using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Qlcheck.Languages.CSharp.Catalog;

// type-name-not-namespace (plan 27, D7): a top-level, non-generic type named `N` where a namespace named `N` is
// declared in the compilation's own source (`compilation.Assembly.GlobalNamespace`, indexed once per compilation by
// simple name). Code in that namespace's parent that writes `N` binds to the namespace (CS0118). Generated files are
// skipped. Finding on the identifier of the type's first declaration; the detail names the first namespace (ordinal).
internal static class TypeNameNamespacePattern
{
    private static readonly ConditionalWeakTable<Compilation, ILookup<string, string>> Index = new();

    private static readonly SyntaxKind[] Declarations =
    [
        SyntaxKind.ClassDeclaration, SyntaxKind.StructDeclaration, SyntaxKind.InterfaceDeclaration, SyntaxKind.EnumDeclaration,
        SyntaxKind.RecordDeclaration, SyntaxKind.RecordStructDeclaration, SyntaxKind.DelegateDeclaration,
    ];

    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        var namespaces = Index.GetValue(ctx.Model.Compilation, BuildIndex);
        foreach (var node in Declarations.SelectMany(ctx.Nodes))
        {
            if (node.Parent is BaseNamespaceDeclarationSyntax or CompilationUnitSyntax
                && ctx.Model.GetDeclaredSymbol(node) is INamedTypeSymbol { Arity: 0 } type
                && type.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() == node
                && namespaces[type.Name].Order(StringComparer.Ordinal).FirstOrDefault() is { } space)
            {
                ctx.Report(id, Identifier(node), $"Namespace `{space}`.");
            }
        }
    }

    private static SyntaxToken Identifier(SyntaxNode declaration) =>
        declaration is DelegateDeclarationSyntax @delegate ? @delegate.Identifier : ((BaseTypeDeclarationSyntax)declaration).Identifier;

    private static ILookup<string, string> BuildIndex(Compilation compilation) =>
        Namespaces(compilation.Assembly.GlobalNamespace).ToLookup(space => space.Name, space => space.ToDisplayString(), StringComparer.Ordinal);

    private static IEnumerable<INamespaceSymbol> Namespaces(INamespaceSymbol parent) =>
        parent.GetNamespaceMembers().SelectMany(child => Namespaces(child).Prepend(child));
}
