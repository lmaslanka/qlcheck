// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// Reads a condition as a collection guard (plan 16): `recv.Contains(item)` on an ICollection<T> or
// `recv.ContainsKey(key)` on an IDictionary<K,V> or IReadOnlyDictionary<K,V>, optionally negated with `!`, resolved by
// symbol. Enumerable.Contains and other extensions are not guards: their receiver may be lazy.
internal static class LookupGuards
{
    private const string ContainsMethod = "Contains";

    private const string ContainsKeyMethod = "ContainsKey";

    private const string CollectionType = "System.Collections.Generic.ICollection`1";

    private const string DictionaryType = "System.Collections.Generic.IDictionary`2";

    private const string ReadOnlyDictionaryType = "System.Collections.Generic.IReadOnlyDictionary`2";

    // The types whose dictionary methods came with .NET Core 2.0 (TargetFrameworks.NetCore20).
    private static readonly HashSet<string> NetCore20Types = new(StringComparer.Ordinal)
    {
        "System.Collections.Generic.Dictionary`2", "System.Collections.Generic.CollectionExtensions",
    };

    public static LookupGuard? Read(SemanticModel model, ExpressionSyntax condition)
    {
        var negated = false;
        var current = Unparenthesized(condition);
        if (current is PrefixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.LogicalNotExpression } not)
        {
            negated = true;
            current = Unparenthesized(not.Operand);
        }

        if (current is not InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax member, ArgumentList.Arguments: [var item] } call
            || model.GetSymbolInfo(call).Symbol is not IMethodSymbol { IsExtensionMethod: false, ReducedFrom: null } method)
        {
            return null;
        }

        var receiverType = model.GetTypeInfo(member.Expression).Type;
        var onDictionary = method.Name == ContainsKeyMethod
            && (Symbols.Is(receiverType, DictionaryType) || Symbols.Is(receiverType, ReadOnlyDictionaryType));
        var onCollection = method.Name == ContainsMethod && Symbols.Is(receiverType, CollectionType);
        return onDictionary || onCollection
            ? new LookupGuard(call, member.Expression, item.Expression, negated, onDictionary)
            : null;
    }

    // Built only from names, `this`, `base`, member accesses and literals, so evaluating it twice gives one answer.
    // Whether the guard's receiver has a method `name` with `arity` parameters, an extension included, in every target
    // of the project (plan 36, D8). Compilations bind against qlcheck's net10 references, so a method of `Dictionary`
    // or `CollectionExtensions` counts only where every target is .NET Core 2.0 or .NET Standard 2.1 and later; one of
    // another type (`ConcurrentDictionary.TryAdd`, a source type) always counts.
    public static bool CanCall(WalkContext ctx, LookupGuard guard, string name, int arity)
    {
        var hasNetCore20 = TargetFrameworks.Allow(ctx, TargetFrameworks.NetCore20);
        return ctx.Model.GetTypeInfo(guard.Receiver).Type is { } type
            && ctx.Model.LookupSymbols(guard.Call.SpanStart, type, name, includeReducedExtensionMethods: true)
                .OfType<IMethodSymbol>()
                .Any(method => method.Parameters.Length == arity && (hasNetCore20 || !NetCore20Types.Contains(Symbols.QualifiedName(method.ContainingType))));
    }

    public static bool IsStable(ExpressionSyntax expression) =>
        expression.DescendantNodesAndSelf().All(node => node is IdentifierNameSyntax
            or ThisExpressionSyntax
            or BaseExpressionSyntax
            or LiteralExpressionSyntax
            or ParenthesizedExpressionSyntax
            or PredefinedTypeSyntax
            or MemberAccessExpressionSyntax { RawKind: (int)SyntaxKind.SimpleMemberAccessExpression });

    // The two expressions are stable and the same code.
    public static bool Same(ExpressionSyntax left, ExpressionSyntax right) =>
        IsStable(left) && IsStable(right) && SyntaxFactory.AreEquivalent(Unparenthesized(left), Unparenthesized(right));

    private static ExpressionSyntax Unparenthesized(ExpressionSyntax expression) =>
        expression is ParenthesizedExpressionSyntax parenthesized ? Unparenthesized(parenthesized.Expression) : expression;
}
