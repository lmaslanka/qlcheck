using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Tests;

public sealed class LookupGuardsTests
{
    [Theory]
    [InlineData("!set.Contains(x)", true, false)]
    [InlineData("list.Contains(x)", false, false)]
    [InlineData("!(set.Contains(x))", true, false)]
    [InlineData("(list.Contains(x))", false, false)]
    [InlineData("map.ContainsKey(\"k\")", false, true)]
    [InlineData("!readOnly.ContainsKey(\"k\")", true, true)]
    [InlineData("concurrent.ContainsKey(\"k\")", false, true)]
    public void Read_recognises_a_contains_guard(string condition, bool negated, bool onDictionary)
    {
        var (guard, _) = Read(condition);

        Assert.NotNull(guard);
        Assert.Equal(negated, guard.Negated);
        Assert.Equal(onDictionary, guard.OnDictionary);
    }

    [Theory]
    [InlineData("array.Contains(x)")]
    [InlineData("sequence.Contains(x)")]
    [InlineData("bag.Contains(x)")]
    [InlineData("text.Contains(\"a\")")]
    [InlineData("set.Contains(x) && list.Contains(x)")]
    public void Read_ignores_other_contains_calls(string condition)
    {
        Assert.Null(Read(condition).Guard);
    }

    [Fact]
    public void Read_returns_the_receiver_and_the_item()
    {
        var (guard, _) = Read("!set.Contains(x)");

        Assert.NotNull(guard);
        Assert.Equal("set", guard.Receiver.ToString());
        Assert.Equal("x", guard.Item.ToString());
    }

    [Theory]
    [InlineData("a", true)]
    [InlineData("this.a", true)]
    [InlineData("a.B.C", true)]
    [InlineData("\"k\"", true)]
    [InlineData("(a)", true)]
    [InlineData("string.Empty", true)]
    [InlineData("GetKey()", false)]
    [InlineData("a[i]", false)]
    [InlineData("i++", false)]
    [InlineData("a.B()", false)]
    public void IsStable_accepts_names_member_accesses_and_literals_only(string expression, bool expected)
    {
        Assert.Equal(expected, LookupGuards.IsStable(SyntaxFactory.ParseExpression(expression)));
    }

    [Theory]
    [InlineData("a.B", "a.B", true)]
    [InlineData("a.B", "a . B", true)]
    [InlineData("a.B", "a.C", false)]
    [InlineData("GetKey()", "GetKey()", false)]
    public void Same_needs_equivalent_stable_expressions(string left, string right, bool expected)
    {
        Assert.Equal(expected, LookupGuards.Same(SyntaxFactory.ParseExpression(left), SyntaxFactory.ParseExpression(right)));
    }

    // Plan 40: the index answers; a source declaration (a polyfill) counts everywhere.
    [Theory]
    [InlineData("map", "TryAdd", "net48", false)]
    [InlineData("map", "TryAdd", "netstandard2.1", true)]
    [InlineData("concurrent", "TryAdd", "net48", true)]
    [InlineData("concurrent", "TryAdd", "netstandard2.0", true)]
    [InlineData("map", "GetValueOrDefault", "netstandard2.0", true)]
    [InlineData("map", "GetValueOrDefault", "net48", true)]
    [InlineData("map", "TryGetValue", "net48", true)]
    public void CanCall_asks_the_index_for_every_target(string receiver, string name, string tfm, bool allowed)
    {
        var ctx = MatchFixtures.Context(
            $$"""
            using System.Collections.Concurrent;
            using System.Collections.Generic;

            namespace System.Collections.Generic
            {
                static class CollectionExtensions
                {
                    public static TValue GetValueOrDefault<TKey, TValue>(this IReadOnlyDictionary<TKey, TValue> dictionary, TKey key, TValue fallback) => fallback;
                }
            }

            class C
            {
                void M(Dictionary<string, int> map, ConcurrentDictionary<string, int> concurrent)
                {
                    if ({{receiver}}.ContainsKey("k"))
                    {
                    }
                }
            }
            """,
            targetFrameworks: [tfm]);
        var guard = LookupGuards.Read(ctx.Model, ctx.Tree.GetRoot().DescendantNodes().OfType<IfStatementSyntax>().Single().Condition);

        Assert.NotNull(guard);
        Assert.Equal(allowed, LookupGuards.CanCall(ctx, guard, name, 2));
    }

    private static (LookupGuard? Guard, ExpressionSyntax Condition) Read(string condition)
    {
        var ctx = MatchFixtures.Context($$"""
            using System.Collections.Concurrent;
            using System.Collections.Generic;
            using System.Linq;

            class Bag
            {
                public bool Contains(int x) => false;
            }

            class C
            {
                void M(
                    HashSet<int> set,
                    List<int> list,
                    int[] array,
                    IEnumerable<int> sequence,
                    Bag bag,
                    string text,
                    Dictionary<string, int> map,
                    IReadOnlyDictionary<string, int> readOnly,
                    ConcurrentDictionary<string, int> concurrent,
                    int x)
                {
                    if ({{condition}})
                    {
                    }
                }
            }
            """);
        var ifStatement = ctx.Tree.GetRoot().DescendantNodes().OfType<IfStatementSyntax>().Single();
        return (LookupGuards.Read(ctx.Model, ifStatement.Condition), ifStatement.Condition);
    }
}
