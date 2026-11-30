using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class RedundantTypeTestPatternTests
{
    private const string Prefix = "        ";

    [Theory]
    [InlineData("var hit = derived is Base;", "derived is Base", "`derived is not null`")]
    [InlineData("var hit = derived is Derived;", "derived is Derived", "`derived is not null`")]
    [InlineData("var hit = foo is IFoo;", "foo is IFoo", "`foo is not null`")]
    [InlineData("var hit = maybe is Base;", "maybe is Base", "`maybe is not null`")]
    [InlineData("var hit = derived is not Base;", "derived is not Base", "`derived is null`")]
    [InlineData("var hit = derived is Base b && b.Ok;", "derived is Base b", "`derived is { } b`")]
    [InlineData("var hit = n is int;", "n is int", "`n is not null`")]
    [InlineData("var hit = n is int k && k > 0;", "n is int k", "`n is { } k`")]
    [InlineData("var hit = n is not int;", "n is not int", "`n is null`")]
    public void Apply_reports_a_type_test_that_is_a_null_check(string statement, string at, string fix)
    {
        var finding = Assert.Single(Run(statement));
        Assert.Equal(Column(statement, at), finding.Column);
        Assert.Contains("null check", finding.Message);
        Assert.Contains(fix, finding.Message);
        Assert.Null(finding.Replacement);
    }

    [Theory]
    [InlineData("var hit = i is int;")]
    [InlineData("var hit = i is int k && k > 0;")]
    public void Apply_reports_a_type_test_on_a_value_type_as_always_true(string statement)
    {
        var finding = Assert.Single(Run(statement));
        Assert.Contains("always true", finding.Message);
    }

    [Theory]
    [InlineData("var hit = based is Derived;")]
    [InlineData("var hit = obj is string;")]
    [InlineData("var hit = dyn is string;")]
    [InlineData("var hit = item is Base;")]
    [InlineData("var hit = derived is TItem;")]
    [InlineData("var hit = i is object;")]
    [InlineData("var hit = derived is var v;")]
    [InlineData("var hit = derived is { Ok: true };")]
    [InlineData("var hit = based is IFoo;")]
    public void Apply_ignores_type_tests_that_can_fail_for_a_non_null_value(string statement)
    {
        Assert.Empty(Run(statement));
    }

    [Fact]
    public void Apply_ignores_a_file_with_errors()
    {
        Assert.Empty(Run("var hit = derived is Base; Missing();"));
    }

    private static int Column(string statement, string at) => Prefix.Length + statement.IndexOf(at, StringComparison.Ordinal) + 1;

    private static IReadOnlyList<Finding> Run(string statement)
    {
        var ctx = MatchFixtures.Context($$"""
            interface IFoo
            {
            }

            class Base
            {
                public bool Ok { get; set; }
            }

            class Derived : Base
            {
            }

            class Foo : IFoo
            {
            }

            class C
            {
                void M<TItem>(Derived derived, Derived? maybe, Base based, Foo foo, object obj, dynamic dyn, TItem item, int i, int? n)
                {
            {{Prefix}}{{statement}}
                }
            }
            """);
        RedundantTypeTestPattern.Apply(ctx, MatchFixtures.Id);
        return ctx.Findings;
    }
}
