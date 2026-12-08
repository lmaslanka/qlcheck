// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// collection-size-compare (plan 25): `size >= 0` or `size < 0` (either way round, `SizeComparisons`) where the size is
// the `Count`, `Length` or `LongLength` of an array, `string`, span or a collection type (`ICollection`,
// `ICollection<T>`, `IReadOnlyCollection<T>`), or a LINQ `Count()`/`LongCount()`. A user type's own `Count` is not
// judged. Generated files are skipped. Finding on the comparison; the detail says which result it always has.
internal static class SizeComparePattern
{
    private const string AlwaysTrue = "It is always true.";

    private const string AlwaysFalse = "It is always false.";

    private static readonly HashSet<string> SizeProperties = new(StringComparer.Ordinal) { "Count", "Length", "LongLength" };

    private static readonly HashSet<string> CountMethods = new(StringComparer.Ordinal) { "Count", "LongCount" };

    private static readonly string[] SizedTypes =
    [
        "System.Collections.ICollection", "System.Collections.Generic.ICollection`1", "System.Collections.Generic.IReadOnlyCollection`1",
        "System.Span`1", "System.ReadOnlySpan`1",
    ];

    private static readonly SyntaxKind[] Comparisons =
    [
        SyntaxKind.GreaterThanOrEqualExpression, SyntaxKind.LessThanOrEqualExpression,
        SyntaxKind.LessThanExpression, SyntaxKind.GreaterThanExpression,
    ];

    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var node in Comparisons.SelectMany(ctx.Nodes))
        {
            var binary = (BinaryExpressionSyntax)node;
            if (SizeComparisons.Read(binary) is { Kind: SizeTestKind.AlwaysTrue or SizeTestKind.AlwaysFalse } test && IsSize(ctx.Model, test.Size))
            {
                ctx.Report(id, binary, test.Kind == SizeTestKind.AlwaysTrue ? AlwaysTrue : AlwaysFalse);
            }
        }
    }

    private static bool IsSize(SemanticModel model, ExpressionSyntax size) =>
        size switch
        {
            InvocationExpressionSyntax invocation => LinqCalls.Resolve(model, invocation) is { } call && CountMethods.Contains(call.Method.Name),
            _ => model.GetSymbolInfo(size).Symbol is IPropertySymbol { ContainingType: { } owner } property
                && SizeProperties.Contains(property.Name)
                && IsSized(owner),
        };

    private static bool IsSized(INamedTypeSymbol owner) =>
        owner.SpecialType is SpecialType.System_String or SpecialType.System_Array
        || Array.Exists(SizedTypes, type => Symbols.Is(owner, type));
}
