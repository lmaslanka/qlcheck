// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// redundant-to-array (plan 19, revived from the plan 01 backlog and widened per D5): a copy that is built and dropped.
// - `s.ToCharArray()` on a `string`, or `span.ToArray()` on a `Span<T>`/`ReadOnlySpan<T>`, that is only the collection
//   of a `foreach` or the target of an element access;
// - `Enumerable.ToList()` or `Enumerable.ToArray()` whose result is at once the receiver of `Count()`, `Any()`,
//   `First()`, `FirstOrDefault()`, `Single()`, `SingleOrDefault()`, `Last()`, `LastOrDefault()`, `Contains()` or
//   `ElementAt()`.
// `foreach (var x in list.ToList())` is not reported: the copy is needed when the loop changes `list`. Finding on the
// copying call, no replacement. Test files are included (D7).
internal static class RedundantToArrayPattern
{
    private const string ToCharArrayMethod = "ToCharArray";

    private const string ToArrayMethod = "ToArray";

    private const string ToListMethod = "ToList";

    private const string EnumerableType = "System.Linq.Enumerable";

    private const string SpanType = "System.Span`1";

    private const string ReadOnlySpanType = "System.ReadOnlySpan`1";

    private static readonly HashSet<string> Terminals = new(StringComparer.Ordinal)
    {
        "Count", "Any", "First", "FirstOrDefault", "Single", "SingleOrDefault", "Last", "LastOrDefault", "Contains", "ElementAt",
    };

    public static void Apply(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.InvocationExpression))
        {
            var call = (InvocationExpressionSyntax)node;
            if (call is not { Expression: MemberAccessExpressionSyntax, ArgumentList.Arguments.Count: 0 }
                || ctx.Model.GetSymbolInfo(call).Symbol is not IMethodSymbol method)
            {
                continue;
            }

            var reported = IsCharOrSpanCopy(method)
                ? IsIteratedOrIndexed(call)
                : IsSequenceCopy(method) && IsQueriedOnce(call);
            if (reported)
            {
                ctx.Report(id, call);
            }
        }
    }

    // `string.ToCharArray()`, or `ToArray()` on a span.
    private static bool IsCharOrSpanCopy(IMethodSymbol method) =>
        method switch
        {
            { Name: ToCharArrayMethod, ContainingType.SpecialType: SpecialType.System_String } => true,
            { Name: ToArrayMethod, ReducedFrom: null } => Symbols.QualifiedName(method.ContainingType) is SpanType or ReadOnlySpanType,
            _ => false,
        };

    // `Enumerable.ToList()` or `Enumerable.ToArray()`.
    private static bool IsSequenceCopy(IMethodSymbol method) =>
        method is { Name: ToListMethod or ToArrayMethod, ReducedFrom: { } extension }
        && Symbols.QualifiedName(extension.ContainingType) == EnumerableType;

    private static bool IsIteratedOrIndexed(InvocationExpressionSyntax call) =>
        call.Parent switch
        {
            CommonForEachStatementSyntax loop => loop.Expression == call,
            ElementAccessExpressionSyntax access => access.Expression == call,
            _ => false,
        };

    // `copy.Terminal(...)`.
    private static bool IsQueriedOnce(InvocationExpressionSyntax call) =>
        call.Parent is MemberAccessExpressionSyntax { Parent: InvocationExpressionSyntax } member
        && member.Expression == call
        && Terminals.Contains(member.Name.Identifier.ValueText);
}
