using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class VagueLookupExceptionPatternTests
{
    [Theory]
    [InlineData("var order = orders.FirstOrDefault(o => o.Number == number) ?? throw new KeyNotFoundException();")]
    [InlineData("var order = orders.FirstOrDefault(o => o.Number == number) ?? throw new InvalidOperationException(\"Order not found\");")]
    [InlineData("var order = orders.FirstOrDefault(o => o.Number == number) ?? throw new InvalidOperationException(NotFound);")]
    [InlineData("var order = orders.FirstOrDefault(o => o.Number == number) ?? throw new InvalidOperationException($\"{nameof(Order)} not found\");")]
    [InlineData("var order = orders.Find(o => o.Number == number); if (order is null) throw new KeyNotFoundException(\"missing\"); Use(order);")]
    [InlineData("var order = orders.SingleOrDefault(o => o.Number == number); if (order == null) { throw new KeyNotFoundException(); } Use(order);")]
    [InlineData("var order = orders.SingleOrDefault(o => o.Number == number); var copy = order ?? throw new KeyNotFoundException();")]
    [InlineData("var order = orders.FirstOrDefault(o => o.Number == number); if (order is null) { Use(number); throw new KeyNotFoundException(); }")]
    public void Apply_reports_a_lookup_exception_that_cannot_name_the_key(string statements)
    {
        Assert.Single(Run(statements));
    }

    [Theory]
    [InlineData("var order = orders.FirstOrDefault(o => o.Number == number) ?? throw new InvalidOperationException($\"Order {number} not found\");")]
    [InlineData("var order = orders.FirstOrDefault(o => o.Number == number) ?? throw new InvalidOperationException(string.Format(\"Order {0} not found\", number));")]
    [InlineData("var order = orders.FirstOrDefault(o => o.Number == number) ?? throw new NotFoundException(nameof(Order), number);")]
    [InlineData("var order = Find(number) ?? throw new KeyNotFoundException();")]
    [InlineData("var order = orders.FirstOrDefault(o => o.Number == number); if (number is null) throw new KeyNotFoundException(); Use(order);")]
    [InlineData("var order = orders.FirstOrDefault(o => o.Number == number); order = Find(number); if (order is null) throw new KeyNotFoundException();")]
    public void Apply_ignores_exceptions_that_can_name_the_key_or_are_not_about_a_lookup(string statements)
    {
        Assert.Empty(Run(statements));
    }

    [Fact]
    public void Apply_ignores_test_files()
    {
        Assert.Empty(Run("var order = orders.FirstOrDefault(o => o.Number == number) ?? throw new KeyNotFoundException();", "OrderTests.cs"));
    }

    private static IReadOnlyList<Finding> Run(string statements, string path = "Repo.cs")
    {
        var ctx = MatchFixtures.Context(
            $$"""
            using System;
            using System.Collections.Generic;
            using System.Linq;

            class Order
            {
                public string Number { get; set; } = "";
            }

            class NotFoundException(string entity, object key) : Exception($"{entity} {key} not found");

            class C
            {
                private const string NotFound = "Order not found";

                void M(List<Order> orders, string? number)
                {
                    {{statements}}
                }

                static Order? Find(string? number) => null;

                static void Use(object? value)
                {
                }
            }
            """,
            path: path);
        VagueLookupExceptionPattern.Apply(ctx, MatchFixtures.Id);
        return ctx.Findings;
    }
}
