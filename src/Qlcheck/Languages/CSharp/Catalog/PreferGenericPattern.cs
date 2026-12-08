// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// prefer-generic (plan 25, D11): `ArrayList`, `Hashtable`, `Queue`, `Stack`, `SortedList` or `CollectionBase` (by
// symbol) created anywhere, or named in the declared type of a field, property, indexer, event, parameter, or method,
// delegate or local function return type, as a type argument or array element type too. A local's declared type is
// not judged (its creation is), nor a member that overrides or implements one (its signature is fixed elsewhere). A
// field or property initialized with a creation of its own declared type gives one Finding, on the declared type.
// Generated files are skipped. Finding on the type syntax or the creation; the detail names the generic replacement.
internal static class PreferGenericPattern
{
    private static readonly Dictionary<string, string> Replacements = new(StringComparer.Ordinal)
    {
        ["System.Collections.ArrayList"] = "Use `List<T>`.",
        ["System.Collections.Hashtable"] = "Use `Dictionary<TKey, TValue>`.",
        ["System.Collections.Queue"] = "Use `Queue<T>`.",
        ["System.Collections.Stack"] = "Use `Stack<T>`.",
        ["System.Collections.SortedList"] = "Use `SortedList<TKey, TValue>`.",
        ["System.Collections.CollectionBase"] = "Use `Collection<T>`.",
    };

    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var type in DeclaredTypes(ctx))
        {
            foreach (var name in type.DescendantNodesAndSelf().OfType<NameSyntax>().Where(name => name.Parent is not (QualifiedNameSyntax or AliasQualifiedNameSyntax)))
            {
                if (Detail(ctx.Model.GetTypeInfo(name).Type) is { } detail)
                {
                    ctx.Report(id, name, detail);
                }
            }
        }

        foreach (var node in ctx.Nodes(SyntaxKind.ObjectCreationExpression).Concat(ctx.Nodes(SyntaxKind.ImplicitObjectCreationExpression)))
        {
            if (ctx.Model.GetTypeInfo(node).Type is { } created && Detail(created) is { } detail && !InitializesItsOwnType(ctx.Model, node, created))
            {
                ctx.Report(id, node, detail);
            }
        }
    }

    private static string? Detail(ITypeSymbol? type) =>
        type is not null && Replacements.TryGetValue(Symbols.QualifiedName(type), out var detail) ? detail : null;

    private static IEnumerable<TypeSyntax> DeclaredTypes(WalkContext ctx) =>
        ctx.Nodes(SyntaxKind.FieldDeclaration).Select(node => ((FieldDeclarationSyntax)node).Declaration.Type)
            .Concat(ctx.Nodes(SyntaxKind.EventFieldDeclaration).Select(node => ((EventFieldDeclarationSyntax)node).Declaration.Type))
            .Concat(Members(ctx, SyntaxKind.PropertyDeclaration).Select(node => ((PropertyDeclarationSyntax)node).Type))
            .Concat(Members(ctx, SyntaxKind.IndexerDeclaration).Select(node => ((IndexerDeclarationSyntax)node).Type))
            .Concat(Members(ctx, SyntaxKind.EventDeclaration).Select(node => ((EventDeclarationSyntax)node).Type))
            .Concat(Members(ctx, SyntaxKind.MethodDeclaration).Select(node => ((MethodDeclarationSyntax)node).ReturnType))
            .Concat(ctx.Nodes(SyntaxKind.DelegateDeclaration).Select(node => ((DelegateDeclarationSyntax)node).ReturnType))
            .Concat(ctx.Nodes(SyntaxKind.LocalFunctionStatement).Select(node => ((LocalFunctionStatementSyntax)node).ReturnType))
            .Concat(ctx.Nodes(SyntaxKind.Parameter)
                .Where(node => node.Parent?.Parent is not { } member || !IsFixedElsewhere(ctx.Model, member))
                .Select(node => ((ParameterSyntax)node).Type)
                .OfType<TypeSyntax>());

    // Member declarations of a kind whose signature is their own.
    private static IEnumerable<SyntaxNode> Members(WalkContext ctx, SyntaxKind kind) =>
        ctx.Nodes(kind).Where(node => !IsFixedElsewhere(ctx.Model, node));

    // An override or an interface implementation: the declaration it follows is judged instead.
    private static bool IsFixedElsewhere(SemanticModel model, SyntaxNode member) =>
        member is MemberDeclarationSyntax
        && model.GetDeclaredSymbol(member) is IMethodSymbol or IPropertySymbol or IEventSymbol
        && model.GetDeclaredSymbol(member) is { } symbol
        && (symbol.IsOverride || Symbols.ImplementsInterface(symbol));

    // `ArrayList _x = new ArrayList();` on a field or property: the declared type is reported instead.
    private static bool InitializesItsOwnType(SemanticModel model, SyntaxNode creation, ITypeSymbol created)
    {
        var declared = creation.Parent switch
        {
            EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax { Parent: VariableDeclarationSyntax { Parent: FieldDeclarationSyntax } declaration } } => declaration.Type,
            EqualsValueClauseSyntax { Parent: PropertyDeclarationSyntax property } => property.Type,
            _ => null,
        };
        return declared is not null && model.GetTypeInfo(declared).Type is { } type && SymbolEqualityComparer.Default.Equals(Symbols.WithoutNullable(type), created);
    }
}
