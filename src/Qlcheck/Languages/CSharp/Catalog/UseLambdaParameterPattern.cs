// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// use-lambda-parameter (plan 31, D10): `GetOrAdd` or `AddOrUpdate` on a `ConcurrentDictionary<TKey, TValue>` (or a
// subclass) whose `key` argument is a simple name (a local, parameter, field or property), and a factory lambda
// (`valueFactory`, `addValueFactory`, `updateValueFactory`) whose first parameter is named (not `_`) and whose body
// reads that same symbol. Finding on the lambda; replacement: the lambda with those reads renamed to its parameter.
internal static class UseLambdaParameterPattern
{
    private const string DictionaryType = "System.Collections.Concurrent.ConcurrentDictionary`2";

    private const string KeyParameter = "key";

    private const string Discard = "_";

    private static readonly HashSet<string> Methods = new(StringComparer.Ordinal) { "GetOrAdd", "AddOrUpdate" };

    private static readonly HashSet<string> Factories = new(StringComparer.Ordinal) { "valueFactory", "addValueFactory", "updateValueFactory" };

    public static void Apply(WalkContext ctx, string id)
    {
        foreach (var invocation in ctx.Nodes(SyntaxKind.InvocationExpression).OfType<InvocationExpressionSyntax>())
        {
            if (ctx.Model.GetSymbolInfo(invocation).Symbol is not IMethodSymbol method
                || !Methods.Contains(method.Name)
                || !Symbols.Is(method.ContainingType, DictionaryType))
            {
                continue;
            }

            var arguments = invocation.ArgumentList.Arguments.Select(argument => (Parameter: ParameterOf(method, invocation.ArgumentList, argument), argument.Expression)).ToList();
            if (arguments.Find(pair => pair.Parameter == KeyParameter).Expression is not IdentifierNameSyntax keyName
                || ctx.Model.GetSymbolInfo(keyName).Symbol is not { Kind: SymbolKind.Local or SymbolKind.Parameter or SymbolKind.Field or SymbolKind.Property } key)
            {
                continue;
            }

            foreach (var (_, expression) in arguments.Where(pair => pair.Parameter is { } name && Factories.Contains(name)))
            {
                ReportFactory(ctx, id, expression, key);
            }
        }
    }

    private static void ReportFactory(WalkContext ctx, string id, ExpressionSyntax expression, ISymbol key)
    {
        if (expression is not LambdaExpressionSyntax lambda || FirstParameter(lambda) is not { } parameter || parameter == Discard)
        {
            return;
        }

        var reads = KeyReads(ctx.Model, lambda, key);
        if (reads.Count > 0)
        {
            ctx.ReportWith(id, lambda, Renamed(lambda, reads, parameter));
        }
    }

    private static string? ParameterOf(IMethodSymbol method, ArgumentListSyntax list, ArgumentSyntax argument)
    {
        if (argument.NameColon is { } nameColon)
        {
            return nameColon.Name.Identifier.ValueText;
        }

        var position = list.Arguments.IndexOf(argument);
        return position < method.Parameters.Length ? method.Parameters[position].Name : null;
    }

    private static string? FirstParameter(LambdaExpressionSyntax lambda) =>
        lambda switch
        {
            SimpleLambdaExpressionSyntax simple => simple.Parameter.Identifier.ValueText,
            ParenthesizedLambdaExpressionSyntax { ParameterList.Parameters: [var first, ..] } => first.Identifier.ValueText,
            _ => null,
        };

    // Reads of the key by its simple name, not as the member name of another access (`other.key`).
    private static List<IdentifierNameSyntax> KeyReads(SemanticModel model, LambdaExpressionSyntax lambda, ISymbol key) =>
        lambda.Body.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>()
            .Where(name => name.Parent is not MemberAccessExpressionSyntax { Name: var member } || member != name)
            .Where(name => SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(name).Symbol, key))
            .ToList();

    private static string Renamed(LambdaExpressionSyntax lambda, List<IdentifierNameSyntax> reads, string parameter) =>
        lambda.ReplaceNodes(reads, (original, _) => SyntaxFactory.IdentifierName(parameter).WithTriviaFrom(original)).ToString();
}
