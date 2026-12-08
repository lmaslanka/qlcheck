// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// unused-type-parameter (plan 28, D16): a type parameter of a method or local function, or of a class, struct or
// record not visible outside the assembly, that no `IdentifierName` in the declaration (every part, for a type) binds
// to. Methods whose signature something else fixes (`Signatures.IsDictated`: public, virtual, override, interface
// implementations...) and bodies that do nothing are skipped; so are interfaces and delegates, where a marker type
// parameter is deliberate. Generated files are skipped. Finding on the type parameter (the first part's, for a type).
internal static class UnusedTypeParameterPattern
{
    private static readonly SyntaxKind[] Types =
    [
        SyntaxKind.ClassDeclaration, SyntaxKind.StructDeclaration, SyntaxKind.RecordDeclaration, SyntaxKind.RecordStructDeclaration,
    ];

    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var node in ctx.Nodes(SyntaxKind.MethodDeclaration).Concat(ctx.Nodes(SyntaxKind.LocalFunctionStatement)))
        {
            if (MethodCandidates(ctx, node) is { } candidates)
            {
                Report(ctx, id, candidates, parameter => IsUsedIn(ctx.Model, node, parameter));
            }
        }

        foreach (var node in Types.SelectMany(ctx.Nodes))
        {
            var declaration = (TypeDeclarationSyntax)node;
            if (declaration.TypeParameterList is { } list
                && ctx.Model.GetDeclaredSymbol(declaration) is { } type
                && type.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() == declaration
                && !Symbols.IsVisibleOutsideAssembly(type))
            {
                Report(ctx, id, list, parameter => IsUsedInAnyPart(ctx, type, parameter));
            }
        }
    }

    // The type parameters of a method or local function whose body does something and whose signature is its own.
    private static TypeParameterListSyntax? MethodCandidates(WalkContext ctx, SyntaxNode node)
    {
        var (list, body) = node switch
        {
            MethodDeclarationSyntax method => (method.TypeParameterList, (SyntaxNode?)method.Body ?? method.ExpressionBody),
            LocalFunctionStatementSyntax local => (local.TypeParameterList, (SyntaxNode?)local.Body ?? local.ExpressionBody),
            _ => (null, null),
        };
        return list is not null && body is not null && !Signatures.DoesNothing(body)
            && ctx.Model.GetDeclaredSymbol(node) is IMethodSymbol symbol && !Signatures.IsDictated(ctx, symbol)
                ? list
                : null;
    }

    private static void Report(WalkContext ctx, string id, TypeParameterListSyntax list, Func<ITypeParameterSymbol, bool> isUsed)
    {
        foreach (var parameter in list.Parameters)
        {
            if (ctx.Model.GetDeclaredSymbol(parameter) is { } symbol && !isUsed(symbol))
            {
                ctx.Report(id, parameter);
            }
        }
    }

    private static bool IsUsedInAnyPart(WalkContext ctx, INamedTypeSymbol type, ITypeParameterSymbol parameter) =>
        type.DeclaringSyntaxReferences.Any(part =>
            IsUsedIn(part.SyntaxTree == ctx.Tree ? ctx.Model : ctx.Model.Compilation.GetSemanticModel(part.SyntaxTree), part.GetSyntax(), parameter));

    private static bool IsUsedIn(SemanticModel model, SyntaxNode declaration, ITypeParameterSymbol parameter) =>
        declaration.DescendantNodes()
            .OfType<IdentifierNameSyntax>()
            .Any(name => name.Identifier.ValueText == parameter.Name && SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(name).Symbol, parameter));
}
