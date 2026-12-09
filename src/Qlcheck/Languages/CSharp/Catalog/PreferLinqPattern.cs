// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// A `foreach` whose braced body is a single `target.Add(e)` (plan 10), with a fix that exists: a fresh
// empty local is built from the source, a target with `AddRange`/`UnionWith` uses it, and anything
// else gives no Finding, since adding to an existing collection has no LINQ form. An `await` in the
// body would make the rewrite concurrent, so such loops are skipped. A collection expression is offered only where
// every target compiles C# 12 (plan 36).
internal static class PreferLinqPattern
{
    private const string AddName = "Add";

    // .NET Core 2.0, .NET Standard 2.1 and .NET Framework 4.7.2; below it the detail names `new HashSet<T>(...)` (plan 40).
    private const string ToHashSetApi = "M:System.Linq.Enumerable.ToHashSet``1(System.Collections.Generic.IEnumerable{``0})~System.Collections.Generic.HashSet{``0}";

    private const int ElementTextLimit = 40;

    private const string ElidedSelect = "Select(...)";

    private static readonly string[] BulkAdds = ["AddRange", "UnionWith"];

    public static void Apply(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.ForEachStatement))
        {
            if (node is ForEachStatementSyntax loop && AddCall(loop) is { } add && Detail(ctx, loop, add) is { } detail)
            {
                ctx.Report(id, loop, detail);
            }
        }
    }

    private static InvocationExpressionSyntax? AddCall(ForEachStatementSyntax loop) =>
        loop.Statement is BlockSyntax { Statements: [ExpressionStatementSyntax { Expression: InvocationExpressionSyntax invocation }] }
        && invocation is { Expression: MemberAccessExpressionSyntax { Name.Identifier.Text: AddName }, ArgumentList.Arguments.Count: 1 }
        && !invocation.DescendantNodes().Any(descendant => descendant.IsKind(SyntaxKind.AwaitExpression))
            ? invocation
            : null;

    private static string? Detail(WalkContext ctx, ForEachStatementSyntax loop, InvocationExpressionSyntax add)
    {
        var target = ((MemberAccessExpressionSyntax)add.Expression).Expression;
        var source = loop.Expression.ToString();
        if (IsFreshEmptyLocal(loop, target))
        {
            var set = TargetFrameworks.Allow(ctx, ToHashSetApi) ? "`ToHashSet()`" : "`new HashSet<T>(...)`";
            var builds = CSharpFeatures.Allow(ctx, CSharpFeatures.CollectionExpression)
                ? $"`ToList()`, {set} or `[.. {source}]`"
                : $"`ToList()` or {set}";
            return $"Build `{target}` from `{source}` ({builds}) instead of adding in a loop.";
        }

        if (BulkAdd(ctx.Model.GetTypeInfo(target).Type) is not { } bulk)
        {
            return null;
        }

        return $"Use `{target}.{bulk}({Items(loop, add.ArgumentList.Arguments[0].Expression, source)})`.";
    }

    // The source itself when the loop adds its variable, else a Select; a long or multi-line element is elided.
    private static string Items(ForEachStatementSyntax loop, ExpressionSyntax element, string source)
    {
        if (element is IdentifierNameSyntax name && name.Identifier.Text == loop.Identifier.Text)
        {
            return source;
        }

        var text = element.ToString();
        return text.Length > ElementTextLimit || text.Contains('\n', StringComparison.Ordinal)
            ? $"{source}.{ElidedSelect}"
            : $"{source}.Select({loop.Identifier.Text} => {text})";
    }

    // The statement before the loop declares the target as an empty collection: `new X()`, `new()` or `[]`.
    private static bool IsFreshEmptyLocal(ForEachStatementSyntax loop, ExpressionSyntax target)
    {
        if (target is not IdentifierNameSyntax name || loop.Parent is not BlockSyntax block)
        {
            return false;
        }

        var index = block.Statements.IndexOf(loop);
        return index > 0
            && block.Statements[index - 1] is LocalDeclarationStatementSyntax { Declaration.Variables: [var variable] }
            && variable.Identifier.Text == name.Identifier.Text
            && variable.Initializer?.Value switch
            {
                BaseObjectCreationExpressionSyntax creation => creation.Initializer is null && creation.ArgumentList is null or { Arguments.Count: 0 },
                CollectionExpressionSyntax collection => collection.Elements.Count == 0,
                _ => false,
            };
    }

    // `AddRange(IEnumerable<T>)` or `UnionWith(IEnumerable<T>)` on the type or a base type.
    private static string? BulkAdd(ITypeSymbol? type)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            var bulk = current.GetMembers()
                .OfType<IMethodSymbol>()
                .FirstOrDefault(method => BulkAdds.Contains(method.Name, StringComparer.Ordinal)
                    && method.Parameters is [{ Type.OriginalDefinition.SpecialType: SpecialType.System_Collections_Generic_IEnumerable_T }]);
            if (bulk is not null)
            {
                return bulk.Name;
            }
        }

        return null;
    }
}
