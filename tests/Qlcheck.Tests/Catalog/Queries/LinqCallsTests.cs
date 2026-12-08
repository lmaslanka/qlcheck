using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Tests;

public sealed class LinqCallsTests
{
    [Theory]
    [InlineData("xs.Count()", "Count", "Enumerable")]
    [InlineData("Enumerable.Count(xs)", "Count", "Enumerable")]
    [InlineData("q.Count()", "Count", "Queryable")]
    [InlineData("q.CountAsync()", "CountAsync", "EntityFramework")]
    public void Resolve_gives_the_name_and_owner_of_a_linq_call(string expression, string name, string owner)
    {
        var call = LinqCalls.Resolve(Context(expression, out var invocation).Model, invocation);

        Assert.NotNull(call);
        Assert.Equal(name, call.Method.Name);
        Assert.Equal(owner, call.Owner.ToString());
    }

    [Fact]
    public void Resolve_ignores_a_user_extension_with_a_linq_name()
    {
        Assert.Null(LinqCalls.Resolve(Context("xs.Count(1)", out var invocation).Model, invocation));
    }

    [Theory]
    [InlineData("xs.Where((x, i) => i > 0)", true)]
    [InlineData("xs.Select((x, i) => x + i)", true)]
    [InlineData("q.Where((x, i) => i > 0)", true)]
    [InlineData("xs.Where(x => x > 0)", false)]
    [InlineData("xs.Select(x => x)", false)]
    public void IsIndexed_tells_the_index_overloads(string expression, bool indexed)
    {
        var call = LinqCalls.Resolve(Context(expression, out var invocation).Model, invocation);

        Assert.Equal(indexed, LinqCalls.IsIndexed(Assert.IsType<LinqCall>(call).Method));
    }

    private static Qlcheck.Languages.CSharp.Catalog.WalkContext Context(string expression, out InvocationExpressionSyntax invocation)
    {
        var ctx = MatchFixtures.Context($$"""
            using System;
            using System.Collections.Generic;
            using System.Linq;
            using Microsoft.EntityFrameworkCore;

            static class Mine
            {
                public static int Count(this IEnumerable<int> source, int extra) => extra;
            }

            class C
            {
                object M(IEnumerable<int> xs, IQueryable<int> q) => {{expression}};
            }

            {{EfCoreStubs.Source}}
            """);
        invocation = ctx.Tree.GetRoot().DescendantNodes().OfType<ArrowExpressionClauseSyntax>()
            .Select(arrow => arrow.Expression).OfType<InvocationExpressionSyntax>().First();
        return ctx;
    }
}
