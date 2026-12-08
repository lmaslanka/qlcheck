// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// unassigned-member (plan 28, D8-D10): a private member nothing assigns. Fields: the compiler's CS0649 (its exact
// rule: `ref` and `out` arguments, partial parts and `[StructLayout]` structs count). Auto-properties: private, not
// partial, no initializer, that `MemberReferences` shows nothing writes in any part of the type. Members with
// attributes and members of EF Core entity types (set by reflection) are skipped. Only reportable trees without
// compile errors (ADR 0003), and not generated files. Finding on the identifier; the detail gives the default.
internal static class UnassignedMemberPattern
{
    internal const string NeverAssignedId = "CS0649";

    private const string NullText = "null";

    private const string FalseText = "false";

    private const string ZeroText = "0";

    private const string DefaultText = "default";

    private static readonly MemberReferenceKind[] Writes =
    [
        MemberReferenceKind.Write, MemberReferenceKind.Out, MemberReferenceKind.Ref, MemberReferenceKind.StatementUpdate,
        MemberReferenceKind.ExpressionUpdate, MemberReferenceKind.Deconstruction,
    ];

    public static void Apply(CompilationContext ctx, string id)
    {
        var trees = ctx.ReportableTrees
            .Where(tree => !ctx.ErrorTrees.Contains(tree) && !GeneratedFiles.IsGenerated(tree.FilePath, tree.GetText().ToString()))
            .ToHashSet();
        foreach (var (identifier, member) in Fields(ctx, trees).Concat(trees.SelectMany(tree => Properties(ctx, tree))))
        {
            if (IsJudged(ctx.Compilation, member))
            {
                var type = member is IFieldSymbol field ? field.Type : ((IPropertySymbol)member).Type;
                ctx.ReportCustom(id, CompilationContext.PathOf(identifier.SyntaxTree!), identifier.GetLocation(), $"{ctx.Message(id)} It is always `{Default(type)}`.");
            }
        }
    }

    // The fields CS0649 names on the judged trees.
    private static IEnumerable<(SyntaxToken Identifier, ISymbol Member)> Fields(CompilationContext ctx, HashSet<SyntaxTree> trees)
    {
        foreach (var diagnostic in ctx.Diagnostics.Where(diagnostic => diagnostic.Id == NeverAssignedId))
        {
            if (diagnostic.Location.SourceTree is { } tree && trees.Contains(tree)
                && tree.GetRoot().FindNode(diagnostic.Location.SourceSpan).FirstAncestorOrSelf<VariableDeclaratorSyntax>() is { } declarator
                && ctx.Compilation.GetSemanticModel(tree).GetDeclaredSymbol(declarator) is IFieldSymbol field)
            {
                yield return (declarator.Identifier, field);
            }
        }
    }

    // The auto-properties of a tree, without an initializer, that nothing writes.
    private static IEnumerable<(SyntaxToken Identifier, ISymbol Member)> Properties(CompilationContext ctx, SyntaxTree tree)
    {
        var model = ctx.Compilation.GetSemanticModel(tree);
        foreach (var declaration in tree.GetRoot().DescendantNodes().OfType<PropertyDeclarationSyntax>())
        {
            if (IsPlainAutoProperty(declaration)
                && model.GetDeclaredSymbol(declaration) is { } property
                && DataTypes.IsAutoProperty(property)
                && !MemberReferences.Of(property, ctx.Compilation, model).Any(reference => Writes.Contains(reference.Kind)))
            {
                yield return (declaration.Identifier, property);
            }
        }
    }

    private static bool IsPlainAutoProperty(PropertyDeclarationSyntax declaration) =>
        declaration is { Initializer: null, ExpressionBody: null } && !declaration.Modifiers.Any(SyntaxKind.PartialKeyword);

    private static bool IsJudged(Compilation compilation, ISymbol member) =>
        member.DeclaredAccessibility == Accessibility.Private
        && member.GetAttributes().IsEmpty
        && !EntityTypes.IsEntity(compilation, member.ContainingType);

    private static string Default(ITypeSymbol type) =>
        type switch
        {
            { SpecialType: SpecialType.System_Boolean } => FalseText,
            { SpecialType: >= SpecialType.System_SByte and <= SpecialType.System_Double } or { SpecialType: SpecialType.System_Decimal } => ZeroText,
            { IsReferenceType: true } => NullText,
            INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } => NullText,
            _ => DefaultText,
        };
}
