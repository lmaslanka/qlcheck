// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// A `[Fact]` or `[Test]` method that never asserts (plan 10). Calls are resolved: a call into a known
// test or mocking library asserts, as does throwing one of a test framework's exceptions, and so does
// a call to a source method whose body asserts, followed up to HelperDepth levels. A call that does not bind, or binds outside the compilation, counts when
// it is named like an assertion (`Assert.True`, `AssertValid`, `VerifyAll`), so the row stays silent
// rather than guess (ADR 0003).
internal static class TestAssertionPattern
{
    private const int HelperDepth = 3;

    private const string AssertWord = "Assert";

    private const string VerifyWord = "Verify";

    private const string ShouldWord = "Should";

    private static readonly HashSet<string> TestAttributes = new(StringComparer.Ordinal) { "Fact", "Test" };

    private static readonly HashSet<string> AssertionTypes = new(StringComparer.Ordinal)
    {
        "Xunit.Assert",
        "NUnit.Framework.Assert",
        "NUnit.Framework.ClassicAssert",
        "NUnit.Framework.StringAssert",
        "NUnit.Framework.CollectionAssert",
        "NUnit.Framework.FileAssert",
        "NUnit.Framework.DirectoryAssert",
        "Microsoft.VisualStudio.TestTools.UnitTesting.Assert",
        "Microsoft.VisualStudio.TestTools.UnitTesting.StringAssert",
        "Microsoft.VisualStudio.TestTools.UnitTesting.CollectionAssert",
    };

    // Throwing an exception from these namespaces fails the test, as Assert does (`XunitException`).
    private static readonly string[] FailureNamespaces = ["Xunit.Sdk", "NUnit.Framework", "Microsoft.VisualStudio.TestTools.UnitTesting"];

    // Every call into these libraries asserts.
    private static readonly string[] AssertionNamespaces = ["FluentAssertions", "Shouldly"];

    // Calls into these libraries assert only when their name starts with one of the prefixes.
    private static readonly Dictionary<string, string[]> MockVerifiers = new(StringComparer.Ordinal)
    {
        ["Moq"] = [VerifyWord],
        ["NSubstitute"] = ["Received", "DidNotReceive"],
    };

    public static void Apply(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.MethodDeclaration))
        {
            if (node is MethodDeclarationSyntax method && IsTest(method) && !Asserts(ctx.Model, method, 0, []))
            {
                ctx.Report(id, method);
            }
        }
    }

    private static bool IsTest(MethodDeclarationSyntax method) =>
        (method.Body is not null || method.ExpressionBody is not null)
        && method.AttributeLists.SelectMany(list => list.Attributes).Any(attribute => TestAttributes.Contains(Names.Attribute(attribute)));

    private static bool Asserts(SemanticModel model, SyntaxNode body, int depth, HashSet<IMethodSymbol> visited) =>
        body.DescendantNodes().Any(node => node switch
        {
            InvocationExpressionSyntax invocation => CallAsserts(model, invocation, depth, visited),
            ThrowStatementSyntax { Expression: { } thrown } => ThrowsFailure(model, thrown),
            ThrowExpressionSyntax throwExpression => ThrowsFailure(model, throwExpression.Expression),
            _ => false,
        });

    private static bool ThrowsFailure(SemanticModel model, ExpressionSyntax thrown)
    {
        for (var type = model.GetTypeInfo(thrown).Type; type is not null; type = type.BaseType)
        {
            var ns = type.ContainingNamespace?.ToDisplayString() ?? string.Empty;
            if (Array.Exists(FailureNamespaces, failure => ns == failure || ns.StartsWith($"{failure}.", StringComparison.Ordinal)))
            {
                return true;
            }
        }

        return false;
    }

    private static bool CallAsserts(SemanticModel model, InvocationExpressionSyntax invocation, int depth, HashSet<IMethodSymbol> visited)
    {
        if (LiteralContext.SymbolOf(model, invocation) is not IMethodSymbol method)
        {
            return NamedLikeAssertion(invocation);
        }

        if (IsLibraryAssertion(method))
        {
            return true;
        }

        var declaration = method.OriginalDefinition.DeclaringSyntaxReferences.FirstOrDefault();
        if (declaration is null || !model.Compilation.ContainsSyntaxTree(declaration.SyntaxTree))
        {
            return NamedLikeAssertion(invocation);
        }

        return depth < HelperDepth
            && visited.Add(method.OriginalDefinition)
            && Asserts(model.Compilation.GetSemanticModel(declaration.SyntaxTree), declaration.GetSyntax(), depth + 1, visited);
    }

    private static bool IsLibraryAssertion(IMethodSymbol method)
    {
        var type = Symbols.QualifiedName(method.ContainingType);
        if (AssertionTypes.Contains(type))
        {
            return true;
        }

        var root = RootNamespace(method.ContainingNamespace);
        return AssertionNamespaces.Contains(root, StringComparer.Ordinal)
            || (MockVerifiers.TryGetValue(root, out var prefixes) && Array.Exists(prefixes, prefix => method.Name.StartsWith(prefix, StringComparison.Ordinal)));
    }

    private static string RootNamespace(INamespaceSymbol? ns)
    {
        while (ns?.ContainingNamespace is { IsGlobalNamespace: false } parent)
        {
            ns = parent;
        }

        return ns?.Name ?? string.Empty;
    }

    // `Assert.True(...)`, `StringAssert.Contains(...)`, `AssertValid()`, `VerifyAll()`, `x.ShouldBe(1)`.
    private static bool NamedLikeAssertion(InvocationExpressionSyntax invocation)
    {
        var name = Names.Invocation(invocation);
        if (name.StartsWith(AssertWord, StringComparison.Ordinal)
            || name.StartsWith(VerifyWord, StringComparison.Ordinal)
            || name.StartsWith(ShouldWord, StringComparison.Ordinal))
        {
            return true;
        }

        return invocation.Expression is MemberAccessExpressionSyntax member
            && member.Expression.ToString().EndsWith(AssertWord, StringComparison.Ordinal);
    }
}
