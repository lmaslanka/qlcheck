// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// accessor-expected-field (plan 28, D5, D6): a property `P` accessor whose only job is one field `F` of its type
// (`get => F`, `get { return F; }`, `set => F = value`, `set { F = value; }`, `this.F` included, or a setter whose one
// field write is `F = value` or `Call(ref F, value)`), where, with a leading `_`, `m_`, `s_` or `t_` dropped and case
// ignored, `F` is not named for `P`, another property is named for `F`, and a field `G` is named for `P`. Generated
// files are skipped. Finding on `F`; the detail names `G`; no replacement (a rotated view's `Width => _height` is
// deliberate).
internal static class AccessorFieldPattern
{
    private static readonly string[] Prefixes = ["m_", "s_", "t_", "_"];

    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var node in ctx.Nodes(SyntaxKind.PropertyDeclaration))
        {
            var declaration = (PropertyDeclarationSyntax)node;
            if (ctx.Model.GetDeclaredSymbol(declaration) is not { } property)
            {
                continue;
            }

            foreach (var used in UsedFields(ctx.Model, declaration, property.ContainingType))
            {
                if (Expected(property, ctx.Model.GetSymbolInfo(used).Symbol as IFieldSymbol) is { } expected)
                {
                    ctx.Report(id, used, $"Expected `{expected.Name}`.");
                }
            }
        }
    }

    // The field name each accessor exists to read or write.
    private static IEnumerable<ExpressionSyntax> UsedFields(SemanticModel model, PropertyDeclarationSyntax declaration, INamedTypeSymbol type)
    {
        if (declaration.ExpressionBody is { } body)
        {
            return Accessors.FieldName(body.Expression) is { } field ? [field] : [];
        }

        return (declaration.AccessorList?.Accessors ?? [])
            .Select(accessor => accessor.IsKind(SyntaxKind.GetAccessorDeclaration) ? Accessors.Returned(accessor) : Accessors.AssignedFromValue(accessor) ?? OnlyFieldWrite(model, accessor, type))
            .OfType<ExpressionSyntax>();
    }

    // In a setter with other statements: its one write of a field of the type, when that is `F = value` or a call
    // passing `ref F` and `value`.
    private static ExpressionSyntax? OnlyFieldWrite(SemanticModel model, AccessorDeclarationSyntax setter, INamedTypeSymbol type)
    {
        var assigned = setter.DescendantNodes().OfType<AssignmentExpressionSyntax>()
            .Select(assignment => (Target: Accessors.FieldName(assignment.Left), FromValue: IsValue(assignment.Right)));
        var byRef = setter.DescendantNodes().OfType<ArgumentSyntax>()
            .Where(argument => argument.RefKindKeyword.IsKind(SyntaxKind.RefKeyword))
            .Select(argument => (Target: Accessors.FieldName(argument.Expression), FromValue: argument.Parent is ArgumentListSyntax list && list.Arguments.Any(other => IsValue(other.Expression))));
        var writes = assigned.Concat(byRef)
            .Where(write => write.Target is not null && model.GetSymbolInfo(write.Target).Symbol is IFieldSymbol field && SymbolEqualityComparer.Default.Equals(field.ContainingType, type))
            .ToList();
        return writes is [{ FromValue: true } only] ? only.Target : null;
    }

    private static bool IsValue(ExpressionSyntax expression) => expression is IdentifierNameSyntax { Identifier.ValueText: Accessors.ValueName };

    // The field named for the property, when the used field is another property's.
    private static IFieldSymbol? Expected(IPropertySymbol property, IFieldSymbol? used)
    {
        if (used is null || !SymbolEqualityComparer.Default.Equals(used.ContainingType, property.ContainingType))
        {
            return null;
        }

        var name = Normal(property.Name);
        var usedName = Normal(used.Name);
        var members = property.ContainingType.GetMembers();
        return name != usedName && members.OfType<IPropertySymbol>().Any(other => Normal(other.Name) == usedName)
            ? members.OfType<IFieldSymbol>().FirstOrDefault(field => !field.IsImplicitlyDeclared && Normal(field.Name) == name)
            : null;
    }

    private static string Normal(string name)
    {
        var prefix = Array.Find(Prefixes, candidate => name.StartsWith(candidate, StringComparison.Ordinal));
        return (prefix is null ? name : name[prefix.Length..]).ToUpperInvariant();
    }
}
