// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// Attributes that should say why (plan 22). obsolete-needs-reason: `[Obsolete]` with no message, or a blank one;
// named `DiagnosticId`/`UrlFormat` arguments are not a message. Any argument that is not a blank string literal or
// `string.Empty` counts as a reason, a constant included (D8). coverage-exclusion-reason: `[ExcludeFromCodeCoverage]`
// with no `Justification`, or a blank one, asked for on every target framework (D7). Generated files are skipped
// (D15).
internal static class ReasonAttributePatterns
{
    private const string ObsoleteName = "Obsolete";

    private const string CoverageExclusionName = "ExcludeFromCodeCoverage";

    private const string JustificationName = "Justification";

    private const string EmptyMember = "Empty";

    public static void Obsolete(WalkContext ctx, string id)
    {
        foreach (var attribute in Attributes(ctx, ObsoleteName))
        {
            var message = attribute.ArgumentList?.Arguments.FirstOrDefault(argument => argument.NameEquals is null);
            if (message is null || IsBlank(message.Expression))
            {
                ctx.Report(id, attribute);
            }
        }
    }

    public static void CoverageExclusion(WalkContext ctx, string id)
    {
        foreach (var attribute in Attributes(ctx, CoverageExclusionName))
        {
            var justification = attribute.ArgumentList?.Arguments.FirstOrDefault(argument => argument.NameEquals?.Name.Identifier.ValueText == JustificationName);
            if (justification is null || IsBlank(justification.Expression))
            {
                ctx.Report(id, attribute);
            }
        }
    }

    private static IEnumerable<AttributeSyntax> Attributes(WalkContext ctx, string name) =>
        GeneratedFiles.IsGenerated(ctx.Path, ctx.Text)
            ? []
            : ctx.Nodes(SyntaxKind.Attribute).Cast<AttributeSyntax>().Where(attribute => Names.Attribute(attribute) == name);

    // A blank string literal, or `string.Empty`.
    private static bool IsBlank(ExpressionSyntax expression) =>
        expression switch
        {
            LiteralExpressionSyntax literal => literal.IsKind(SyntaxKind.StringLiteralExpression) && string.IsNullOrWhiteSpace(literal.Token.ValueText),
            MemberAccessExpressionSyntax { Name.Identifier.ValueText: EmptyMember, Expression: var type } => type is PredefinedTypeSyntax || Names.TypeText(type) == nameof(String),
            _ => false,
        };
}
