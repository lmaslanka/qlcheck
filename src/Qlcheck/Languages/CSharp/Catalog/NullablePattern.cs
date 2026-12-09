// Copyright (c) qlcheck contributors.
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// The compiler's own nullable warnings as Findings, only where `dotnet build` would give them: a
// reportable tree with no compile errors, in a project whose targets carry nullable annotations.
// Regions where nullable warnings are off give nothing, because the compiler gives nothing there.
internal static class NullablePattern
{
    private const string UninitializedId = "CS8618";

    private const string TextSeparator = "; ";

    // CS8618's row where `required` does not compile (plan 36, D7; plan 40, D8): the json message without `required`.
    private const string BeforeRequiredMessage = "Non-nullable fields and properties should be set before the constructor exits; initialize them or make them nullable.";

    // Added when a CS8618 text lacks `RequiredMarker` (a Roslyn update reworded it), so the text still offers `required`.
    private const string RequiredWarning = "The compiler text suggests `required`, which this project cannot use (C# 11 and .NET 7).";

    // The start of CS8618's closing sentence in each of Roslyn 5.9's forms.
    private const string RequiredMarker = " Consider adding the 'required' modifier";

    public static void Apply(CompilationContext ctx, string id, params string[] compilerIds)
    {
        if (!ctx.HasNullableAnnotatedTarget)
        {
            return;
        }

        var groups = ctx.Diagnostics
            .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Warning && compilerIds.Contains(diagnostic.Id))
            .Where(diagnostic => diagnostic.Location.SourceTree is { } tree && ctx.Includes(tree) && !ctx.ErrorTrees.Contains(tree))
            .Where(diagnostic => diagnostic.Id != UninitializedId || !InPartialType(diagnostic))
            .GroupBy(diagnostic => (diagnostic.Location.SourceTree!, diagnostic.Location.SourceSpan.Start));

        var belowRequired = compilerIds.Contains(UninitializedId) && !CSharpFeatures.Allow(ctx, CSharpFeatures.RequiredMembers);

        // CS8618 is given once per member at a constructor, so one location can carry several
        // warnings; they become one Finding whose message keeps every member's text.
        foreach (var group in groups)
        {
            var first = group.First();
            var path = CompilationContext.PathOf(first.Location.SourceTree!);
            var (message, text) = belowRequired
                ? BelowRequired(group.Select(diagnostic => diagnostic.GetMessage(CultureInfo.InvariantCulture)).ToList())
                : (ctx.Message(id), CompilerText(group.ToList()));
            ctx.ReportCustom(id, path, first.Location, $"{message} ({text})");
        }
    }

    // CS8618's text without its closing "Consider adding the 'required' modifier ..." sentence (plan 40, D8); null when
    // the text lacks it.
    internal static string? WithoutRequired(string text)
    {
        var at = text.IndexOf(RequiredMarker, StringComparison.Ordinal);
        return at < 0 ? null : text[..at];
    }

    // The message and compiler text of a CS8618 Finding where `required` does not compile: each text cut before its
    // `required` sentence; a text without the marker stays, and the message then warns that it suggests `required`.
    internal static (string Message, string Text) BelowRequired(IReadOnlyList<string> texts)
    {
        var cut = texts.Select(WithoutRequired).ToList();
        var message = cut.Contains(null) ? $"{BeforeRequiredMessage} {RequiredWarning}" : BeforeRequiredMessage;
        return (message, $"{UninitializedId}: {string.Join(TextSeparator, cut.Select((text, index) => text ?? texts[index]))}");
    }

    private static string CompilerText(List<Diagnostic> diagnostics) =>
        string.Join(
            TextSeparator,
            diagnostics.GroupBy(diagnostic => diagnostic.Id).Select(group =>
                $"{group.Key}: {string.Join(TextSeparator, group.Select(diagnostic => diagnostic.GetMessage(CultureInfo.InvariantCulture)))}"));

    // Another part of a partial type, possibly not scanned, may initialize the member.
    private static bool InPartialType(Diagnostic diagnostic)
    {
        var tree = diagnostic.Location.SourceTree!;
        var node = tree.GetRoot().FindNode(diagnostic.Location.SourceSpan);
        return node.FirstAncestorOrSelf<TypeDeclarationSyntax>()?.Modifiers.Any(SyntaxKind.PartialKeyword) == true;
    }
}
