// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// prefer-single (plan 18): a lookup that expects exactly one object but does not say so with `Single`.
// Shape a: First/FirstOrDefault (sync or async) whose predicate compares the element's key with `==`, alone or as an
// operand of a top-level `&&`. A key matches at most one object, so `First` only hides a duplicate; the replacement
// renames the method to its Single form. Test files are skipped (D2); Last is not a lookup by key (D5).
internal static class PreferSinglePattern
{
    private const string FirstName = "First";

    private const string SingleName = "Single";

    public static void Apply(WalkContext ctx, string id)
    {
        if (ctx.IsTestFile)
        {
            return;
        }

        foreach (var node in ctx.Nodes(SyntaxKind.InvocationExpression))
        {
            var invocation = (InvocationExpressionSyntax)node;
            if (Lookups.Kind(ctx.Model, invocation) is LookupKind.First or LookupKind.FirstOrDefault
                && MethodName(invocation) is { } name
                && ComparedKey(ctx, invocation) is { } key)
            {
                var single = SingleName + name.ValueText[FirstName.Length..];
                var detail = $"`{key.Name}` is a key, so at most one object matches: use `{single}`.";
                ctx.ReportCustom(id, name, $"{ctx.Message(id)} {detail}", single);
            }
        }
    }

    private static SyntaxToken? MethodName(InvocationExpressionSyntax invocation) =>
        invocation.Expression switch
        {
            MemberAccessExpressionSyntax member => member.Name.Identifier,
            SimpleNameSyntax simple => simple.Identifier,
            _ => null,
        };

    // The key property the call's predicate compares with `==`, or null.
    private static IPropertySymbol? ComparedKey(WalkContext ctx, InvocationExpressionSyntax invocation)
    {
        var lambda = invocation.ArgumentList.Arguments
            .Select(argument => argument.Expression)
            .OfType<LambdaExpressionSyntax>()
            .FirstOrDefault();
        var parameter = lambda switch
        {
            SimpleLambdaExpressionSyntax simple => simple.Parameter,
            ParenthesizedLambdaExpressionSyntax { ParameterList.Parameters: [var only] } => only,
            _ => null,
        };
        if (parameter is null || lambda?.ExpressionBody is not { } body || ctx.Model.GetDeclaredSymbol(parameter) is not { } element)
        {
            return null;
        }

        return KeyComparisons(body)
            .Select(side => KeyOf(ctx, element, side))
            .FirstOrDefault(key => key is not null);
    }

    // The two sides of each `==` in the body, looking through a top-level `&&`.
    private static IEnumerable<ExpressionSyntax> KeyComparisons(ExpressionSyntax body) =>
        body switch
        {
            BinaryExpressionSyntax { RawKind: (int)SyntaxKind.LogicalAndExpression } and => KeyComparisons(and.Left).Concat(KeyComparisons(and.Right)),
            BinaryExpressionSyntax { RawKind: (int)SyntaxKind.EqualsExpression } equals => [equals.Left, equals.Right],
            ParenthesizedExpressionSyntax parenthesized => KeyComparisons(parenthesized.Expression),
            _ => [],
        };

    // `x.P` where `x` is the lambda's parameter and `P` is a key of its type.
    private static IPropertySymbol? KeyOf(WalkContext ctx, IParameterSymbol element, ExpressionSyntax side) =>
        side is MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax receiver } access
        && SymbolEqualityComparer.Default.Equals(ctx.Model.GetSymbolInfo(receiver).Symbol, element)
        && ctx.Model.GetSymbolInfo(access).Symbol is IPropertySymbol property
        && Lookups.IsKey(element.Type, property)
            ? property
            : null;
}
