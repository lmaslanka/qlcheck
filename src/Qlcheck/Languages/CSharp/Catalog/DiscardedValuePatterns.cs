// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// Rows about values that are made and then dropped (plan 12).
internal static class DiscardedValuePatterns
{
    private const string PureName = "System.Diagnostics.Contracts.PureAttribute";

    // Types whose methods only compute a result: immutable values, LINQ's deferred queries and math.
    private static readonly HashSet<string> PureTypes = new(StringComparer.Ordinal)
    {
        "System.String", "System.Linq.Enumerable", "System.Linq.Queryable", "System.Math", "System.MathF",
        "System.DateTime", "System.DateTimeOffset", "System.TimeSpan", "System.DateOnly", "System.TimeOnly",
    };

    private const string ImmutableNamespace = "System.Collections.Immutable";

    private static readonly string[] AwaitableNames = ["System.Threading.Tasks.Task", "System.Threading.Tasks.ValueTask"];

    // Like Sonar's S1848: `new Foo(...);` as a statement. Work done only for its side effects belongs in a method.
    public static void UseCreatedObject(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.ExpressionStatement))
        {
            if (node is ExpressionStatementSyntax { Expression: ObjectCreationExpressionSyntax creation })
            {
                ctx.Report(id, creation);
            }
        }
    }

    // Like Sonar's S2201: a call, used as a statement, to a method that only computes its result: `text.Trim();`,
    // `items.Where(p);`, `list.Add(x)` on an immutable list, or a `[Pure]` method. The call does nothing.
    public static void UseReturnValue(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.ExpressionStatement))
        {
            if (node is ExpressionStatementSyntax { Expression: InvocationExpressionSyntax invocation }
                && ctx.Model.GetSymbolInfo(invocation).Symbol is IMethodSymbol { ReturnsVoid: false } method
                && IsPure(method))
            {
                ctx.Report(id, invocation, $"Use the result of `{method.Name}`; the call changes nothing on its own.");
            }
        }
    }

    private static bool IsPure(IMethodSymbol method) =>
        PureTypes.Contains(Symbols.QualifiedName(method.ContainingType))
        || method.ContainingNamespace?.ToDisplayString() == ImmutableNamespace
        || method.GetAttributes().Any(attribute => attribute.AttributeClass is { } type && Symbols.QualifiedName(type) == PureName);

    // A private method that returns a value every caller in its type drops, so it could return nothing. Methods that
    // return a task, are passed as a delegate or are never called are skipped.
    public static void UnusedReturn(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.MethodDeclaration))
        {
            var declaration = (MethodDeclarationSyntax)node;
            if (ctx.Model.GetDeclaredSymbol(declaration) is not { DeclaredAccessibility: Accessibility.Private, ReturnsVoid: false } method
                || AwaitableNames.Any(name => Symbols.Is(method.ReturnType, name))
                || References(ctx, method).ToList() is not { Count: > 0 } references
                || !references.All(reference => reference.Parent is InvocationExpressionSyntax { Parent: ExpressionStatementSyntax } call && call.Expression == reference
                    || reference.Parent is MemberAccessExpressionSyntax { Parent: InvocationExpressionSyntax { Parent: ExpressionStatementSyntax } } member && member.Name == reference))
            {
                continue;
            }

            ctx.Report(id, declaration.Identifier, "Every caller ignores the result; make it return nothing.");
        }
    }

    // The names bound to the method anywhere in its type, in every part.
    private static IEnumerable<SimpleNameSyntax> References(WalkContext ctx, IMethodSymbol method)
    {
        foreach (var reference in method.ContainingType.DeclaringSyntaxReferences)
        {
            var model = reference.SyntaxTree == ctx.Tree ? ctx.Model : ctx.Model.Compilation.GetSemanticModel(reference.SyntaxTree);
            foreach (var name in reference.GetSyntax().DescendantNodes().OfType<SimpleNameSyntax>().Where(name => name.Identifier.Text == method.Name))
            {
                var info = model.GetSymbolInfo(name);
                if ((info.Symbol is { } symbol ? [symbol] : info.CandidateSymbols).Any(candidate => SymbolEqualityComparer.Default.Equals(candidate.OriginalDefinition, method.OriginalDefinition)))
                {
                    yield return name;
                }
            }
        }
    }
}
