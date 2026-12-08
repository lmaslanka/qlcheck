// Copyright (c) qlcheck contributors.
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// no-inline-suppression (plan 22): `[SuppressMessage]` and `[UnconditionalSuppressMessage]` on any target, with or
// without a Justification (D13); and a `#pragma warning disable` that hides a compiler warning qlcheck reports:
// a bare one, one listing such an id (`CS8602` or `8602`), or `nullable` (every nullable warning). The detail names
// the hidden rows, from `CompilationEngine.CompilerIds`. `#pragma warning restore`, other ids and `#nullable` are not
// reported (D12). Generated files are skipped (D15).
internal static class InlineSuppressionPattern
{
    private const string CompilerPrefix = "CS";

    private const string NullableKeyword = "nullable";

    // Nullable warnings are numbered CS8600-CS8799.
    private const int FirstNullableWarning = 8600;

    private const int LastNullableWarning = 8799;

    private static readonly string[] SuppressAttributes = ["SuppressMessage", "UnconditionalSuppressMessage"];

    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var attribute in ctx.Nodes(SyntaxKind.Attribute))
        {
            if (Array.IndexOf(SuppressAttributes, Names.Attribute(attribute)) >= 0)
            {
                ctx.Report(id, attribute);
            }
        }

        foreach (var trivia in ctx.Tree.GetRoot().DescendantTrivia(descendIntoTrivia: true))
        {
            if (trivia.GetStructure() is PragmaWarningDirectiveTriviaSyntax { DisableOrRestoreKeyword.RawKind: (int)SyntaxKind.DisableKeyword } pragma
                && Hidden(pragma) is { Count: > 0 } rows)
            {
                ctx.Report(id, pragma, $"This also hides qlcheck's {string.Join(", ", rows.Select(row => $"`{row}`"))} Findings.");
            }
        }
    }

    // The compiler-backed rows whose warnings the pragma disables, in id order.
    private static List<string> Hidden(PragmaWarningDirectiveTriviaSyntax pragma)
    {
        var codes = pragma.ErrorCodes.Select(Code).ToList();
        return CompilationEngine.CompilerIds
            .Where(row => codes.Count == 0 || Array.Exists(row.Value, compilerId => codes.Exists(code => Disables(code, compilerId))))
            .Select(row => row.Key)
            .Order(StringComparer.Ordinal)
            .ToList();
    }

    // `CS8602` and `8602` both name CS8602; `nullable` stays as written.
    private static string Code(ExpressionSyntax code) =>
        code is LiteralExpressionSyntax { Token.Value: int number } ? CompilerPrefix + number.ToString("D4", CultureInfo.InvariantCulture) : code.ToString();

    private static bool Disables(string code, string compilerId) =>
        string.Equals(code, compilerId, StringComparison.OrdinalIgnoreCase) || (code == NullableKeyword && IsNullableWarning(compilerId));

    private static bool IsNullableWarning(string compilerId) =>
        int.TryParse(compilerId.AsSpan(CompilerPrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var number)
        && number is >= FirstNullableWarning and <= LastNullableWarning;
}
