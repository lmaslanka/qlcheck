// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// no-datetime-primary-key (plan 22): a `DateTime`, `DateTimeOffset`, `DateOnly` or `TimeOnly` property (nullable
// unwrapped, D9) that is its class's single-property key. A `[PrimaryKey]` naming only it; else, when the class has
// `[Key]`s, it is the only one; else the `Id`/`<Class>Id` convention, when a `DbSet<T>` for the class exists. Composite
// keys are skipped (D9); a fluent `HasKey` is not read. Generated files are skipped (D15). Finding on the type.
internal static class DateTimeKeyPattern
{
    private const string IdSuffix = "Id";

    private static readonly string[] TimeTypes = ["System.DateTimeOffset", "System.DateOnly", "System.TimeOnly"];

    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var node in ctx.Nodes(SyntaxKind.PropertyDeclaration))
        {
            var declaration = (PropertyDeclarationSyntax)node;
            if (ctx.Model.GetDeclaredSymbol(declaration) is { } property && IsTime(property.Type) && IsSingleKey(ctx, property))
            {
                ctx.Report(id, declaration.Type);
            }
        }
    }

    private static bool IsTime(ITypeSymbol type)
    {
        var value = type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable ? nullable.TypeArguments[0] : type;
        return value.SpecialType == SpecialType.System_DateTime || Array.Exists(TimeTypes, name => Symbols.QualifiedName(value) == name);
    }

    private static bool IsSingleKey(WalkContext ctx, IPropertySymbol property)
    {
        var type = property.ContainingType;
        if (EntityKeys.PrimaryKey(type) is { } primaryKey)
        {
            return EntityKeys.Names(primaryKey) is [var only] && only == property.Name;
        }

        var keys = type.GetMembers().OfType<IPropertySymbol>().Count(EntityKeys.HasKey) + EntityKeys.InheritedKeyCount(type);
        if (keys > 0)
        {
            return keys == 1 && EntityKeys.HasKey(property);
        }

        return (property.Name == IdSuffix || property.Name == type.Name + IdSuffix) && EntityTypes.IsEntity(ctx.Model.Compilation, type);
    }
}
