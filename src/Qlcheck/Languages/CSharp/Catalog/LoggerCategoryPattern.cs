// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// logger-generic-matches-type (plan 26, logger-matches-type folded in): a logger whose category is not the innermost
// type that uses it (D3), a base class or interface included. Injection: an `ILogger<T>` parameter of an instance
// constructor or a primary constructor. `T` is compared by `OriginalDefinition`; a type parameter or an error type is
// skipped. Test files (D5) and generated files are skipped. Finding on the type syntax naming `T`; replacement the
// containing type's name with its type parameters as declared (D4); the detail names both types.
internal static class LoggerCategoryPattern
{
    private const string GenericLogger = "Microsoft.Extensions.Logging.ILogger`1";

    public static void Apply(WalkContext ctx, string id)
    {
        if (ctx.IsTestFile || GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var node in ctx.Nodes(SyntaxKind.Parameter))
        {
            var parameter = (ParameterSyntax)node;
            if (InjectingType(parameter) is { } owner
                && parameter.Type?.DescendantNodesAndSelf().OfType<GenericNameSyntax>().FirstOrDefault() is { TypeArgumentList.Arguments: [var argument] }
                && ctx.Model.GetDeclaredSymbol(parameter)?.Type is INamedTypeSymbol type
                && Symbols.QualifiedName(type) == GenericLogger)
            {
                Judge(ctx, id, owner, argument, type.TypeArguments[0]);
            }
        }
    }

    // The type whose instance constructor or primary constructor declares the parameter.
    private static TypeDeclarationSyntax? InjectingType(ParameterSyntax parameter) =>
        parameter.Parent?.Parent switch
        {
            ConstructorDeclarationSyntax constructor when !constructor.Modifiers.Any(SyntaxKind.StaticKeyword) => constructor.Parent as TypeDeclarationSyntax,
            TypeDeclarationSyntax primary => primary,
            _ => null,
        };

    private static void Judge(WalkContext ctx, string id, TypeDeclarationSyntax owner, TypeSyntax named, ITypeSymbol category)
    {
        if (category is ITypeParameterSymbol || category.TypeKind == TypeKind.Error
            || ctx.Model.GetDeclaredSymbol(owner) is not { } containing
            || SymbolEqualityComparer.Default.Equals(category.OriginalDefinition, containing.OriginalDefinition))
        {
            return;
        }

        var replacement = $"{owner.Identifier.ValueText}{owner.TypeParameterList}";
        var detail = $"Category `{category.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)}`, used in `{replacement}`.";
        ctx.ReportCustom(id, named, $"{ctx.Message(id)} {detail}", replacement);
    }
}
