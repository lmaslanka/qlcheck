using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Tests;

public sealed class AsyncFunctionsTests
{
    private const string Marker = "Mark";

    [Theory]
    [InlineData("async Task M() { Mark(); await Task.Yield(); }", "MethodDeclarationSyntax", true)]
    [InlineData("void M() { Mark(); }", "MethodDeclarationSyntax", false)]
    [InlineData("void M() { Func<Task> f = async () => { Mark(); await Task.Yield(); }; }", "ParenthesizedLambdaExpressionSyntax", true)]
    [InlineData("void M() { Func<Task> f = async delegate { Mark(); await Task.Yield(); }; }", "AnonymousMethodExpressionSyntax", true)]
    [InlineData("void M() { async Task Local() { Mark(); await Task.Yield(); } }", "LocalFunctionStatementSyntax", true)]
    [InlineData("async Task M() { Action a = () => Mark(); await Task.Yield(); }", "ParenthesizedLambdaExpressionSyntax", false)]
    [InlineData("async Task M() { void Local() => Mark(); await Task.Yield(); }", "LocalFunctionStatementSyntax", false)]
    [InlineData("int P { get { Mark(); return 1; } }", "AccessorDeclarationSyntax", false)]
    public void Innermost_is_the_nearest_enclosing_function_and_IsAsync_reads_its_modifier(string member, string kind, bool isAsync)
    {
        var mark = Mark(member);

        var function = AsyncFunctions.Innermost(mark);

        Assert.Equal(kind, function!.GetType().Name);
        Assert.Equal(isAsync, AsyncFunctions.IsAsync(function));
    }

    [Theory]
    [InlineData("async Task M() { lock (_gate) { Mark(); } await Task.Yield(); }", true)]
    [InlineData("async Task M() { Mark(); lock (_gate) { } await Task.Yield(); }", false)]
    [InlineData("void M() { lock (_gate) { Func<Task> f = async () => { Mark(); await Task.Yield(); }; } }", false)]
    public void InLock_is_a_lock_between_the_node_and_its_function(string member, bool inLock)
    {
        var mark = Mark(member);

        Assert.Equal(inLock, AsyncFunctions.InLock(mark, AsyncFunctions.Innermost(mark)!));
    }

    private static SyntaxNode Mark(string member)
    {
        var ctx = MatchFixtures.Context($$"""
            using System;
            using System.Threading.Tasks;

            class C
            {
                private readonly object _gate = new();

                {{member}}

                static void Mark() { }
            }
            """);
        return ctx.Tree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>()
            .First(call => call.Expression is IdentifierNameSyntax { Identifier.ValueText: Marker });
    }
}
