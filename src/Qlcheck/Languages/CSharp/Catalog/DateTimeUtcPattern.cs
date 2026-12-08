// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// datetime-utc (plan 24a): a `DateTime.Now` read that records an instant (D5): assigned to a field or property
// (`=`, `??=`, an object or `with` initializer, a field or property initializer), passed to a constructor, or an
// operand of a comparison or `-` whose other side is a `DateTime` that is not itself a clock read (that is
// no-datetime-now-timing's). Directly, or through a local declared from it and not written before the use. Display,
// components, other method arguments, `UtcNow`, `Today` and `DateTimeOffset.Now` are not reported. Generated files
// are skipped, and the row is silent where testable-clock runs, whose detail carries the fix (D3). Finding on the
// `DateTime.Now` access.
internal static class DateTimeUtcPattern
{
    private static readonly SyntaxKind[] Comparisons =
    [
        SyntaxKind.EqualsExpression, SyntaxKind.NotEqualsExpression, SyntaxKind.LessThanExpression,
        SyntaxKind.LessThanOrEqualExpression, SyntaxKind.GreaterThanExpression, SyntaxKind.GreaterThanOrEqualExpression,
        SyntaxKind.SubtractExpression,
    ];

    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text) || ctx.IsSelected(TestableClockPattern.Id))
        {
            return;
        }

        foreach (var node in ctx.Nodes(SyntaxKind.SimpleMemberAccessExpression))
        {
            var access = (ExpressionSyntax)node;
            if (IsRecorded(ctx, access))
            {
                ctx.Report(id, access);
            }
        }
    }

    // A `DateTime.Now` access whose value records an instant.
    internal static bool IsRecorded(WalkContext ctx, ExpressionSyntax access) =>
        Clock.Read(ctx.Model, access) == ClockRead.DateTimeNow && Uses(ctx, access).Any(use => Records(ctx, use));

    // Where the value goes: the access itself, or each later read of a local declared from it.
    private static IEnumerable<ExpressionSyntax> Uses(WalkContext ctx, ExpressionSyntax access)
    {
        var value = Shapes.Outermost(access);
        if (value.Parent is not EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax declarator }
            || ctx.Model.GetDeclaredSymbol(declarator) is not ILocalSymbol local)
        {
            return [value];
        }

        var scope = declarator.Ancestors().FirstOrDefault(ancestor => ancestor is BlockSyntax or ArrowExpressionClauseSyntax) ?? declarator.Parent!;
        return scope.DescendantNodes()
            .OfType<IdentifierNameSyntax>()
            .Where(name => name.SpanStart > declarator.Span.End
                && SymbolEqualityComparer.Default.Equals(ctx.Model.GetSymbolInfo(name).Symbol, local)
                && Clock.Traced(ctx.Model, name) is not null)
            .Select(Shapes.Outermost);
    }

    private static bool Records(WalkContext ctx, ExpressionSyntax value) =>
        value.Parent switch
        {
            AssignmentExpressionSyntax assignment when assignment.Right == value =>
                ctx.Model.GetSymbolInfo(assignment.Left).Symbol is IFieldSymbol or IPropertySymbol,
            EqualsValueClauseSyntax { Parent: PropertyDeclarationSyntax or VariableDeclaratorSyntax { Parent.Parent: FieldDeclarationSyntax } } => true,
            ArgumentSyntax { Parent.Parent: BaseObjectCreationExpressionSyntax } => true,
            BinaryExpressionSyntax binary when Array.IndexOf(Comparisons, binary.Kind()) >= 0 =>
                IsRecordedInstant(ctx, binary.Left == value ? binary.Right : binary.Left),
            _ => false,
        };

    // The other side of a comparison is a `DateTime` that is not a clock read.
    private static bool IsRecordedInstant(WalkContext ctx, ExpressionSyntax other) =>
        ctx.Model.GetTypeInfo(other).Type?.SpecialType == SpecialType.System_DateTime && Clock.Traced(ctx.Model, other) is null;
}
