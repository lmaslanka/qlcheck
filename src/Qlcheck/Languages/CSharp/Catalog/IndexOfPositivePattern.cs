// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// indexof-not-positive (plan 24b): `IndexOf(...) > 0` or `>= 1`, or the mirrored `0 < IndexOf(...)` / `1 <=`, where
// the call is the BCL's `string`, `List<T>`, `Array` or `MemoryExtensions` (span) `IndexOf`. A stored index is how
// "not at the start" is written on purpose, so only a call compared directly counts. Generated files are skipped.
// Finding on the comparison; no replacement.
internal static class IndexOfPositivePattern
{
    private const string IndexOfName = "IndexOf";

    private static readonly HashSet<string> Owners = new(StringComparer.Ordinal)
    {
        "System.String", "System.Collections.Generic.List`1", "System.Array", "System.MemoryExtensions",
    };

    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var node in ctx.Nodes(SyntaxKind.GreaterThanExpression)
            .Concat(ctx.Nodes(SyntaxKind.GreaterThanOrEqualExpression))
            .Concat(ctx.Nodes(SyntaxKind.LessThanExpression))
            .Concat(ctx.Nodes(SyntaxKind.LessThanOrEqualExpression)))
        {
            if (node is BinaryExpressionSyntax binary && Call(ctx.Model, binary) is { } call && IsBclIndexOf(ctx.Model, call))
            {
                ctx.Report(id, binary);
            }
        }
    }

    // The call side of `call > 0`, `call >= 1`, `0 < call` or `1 <= call`.
    private static ExpressionSyntax? Call(SemanticModel model, BinaryExpressionSyntax binary) =>
        (binary.Kind(), Constant(model, binary.Left), Constant(model, binary.Right)) switch
        {
            (SyntaxKind.GreaterThanExpression, _, 0) or (SyntaxKind.GreaterThanOrEqualExpression, _, 1) => binary.Left,
            (SyntaxKind.LessThanExpression, 0, _) or (SyntaxKind.LessThanOrEqualExpression, 1, _) => binary.Right,
            _ => null,
        };

    private static int? Constant(SemanticModel model, ExpressionSyntax operand) =>
        model.GetConstantValue(operand) is { HasValue: true, Value: int value } ? value : null;

    private static bool IsBclIndexOf(SemanticModel model, ExpressionSyntax operand) =>
        Shapes.Unwrapped(operand) is InvocationExpressionSyntax invocation
        && model.GetSymbolInfo(invocation).Symbol is IMethodSymbol { Name: IndexOfName, ContainingType: { } type }
        && Owners.Contains(Symbols.QualifiedName(type.OriginalDefinition));
}
