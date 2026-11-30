using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class PreferSinglePatternTests
{
    [Theory]
    [InlineData("var car = cars.First(c => c.Id == id);", "Single")]
    [InlineData("var car = cars.FirstOrDefault(c => id == c.CarId);", "SingleOrDefault")]
    [InlineData("var car = cars.First(c => c.Id == id && c.Colour == colour);", "Single")]
    [InlineData("var car = cars.First((Car c) => c.Id == id);", "Single")]
    [InlineData("var car = await db.Cars.FirstAsync(c => c.Id == id);", "SingleAsync")]
    [InlineData("var car = await db.Cars.FirstOrDefaultAsync(c => c.Id == id);", "SingleOrDefaultAsync")]
    [InlineData("var car = Enumerable.First(cars, c => c.Id == id);", "Single")]
    [InlineData("var order = orders.First(o => o.Id == id);", "Single")]
    public void Apply_reports_first_on_a_key_with_single_as_replacement(string statement, string replacement)
    {
        var finding = Assert.Single(Run(statement));
        Assert.Equal(replacement, finding.Replacement);
        Assert.Contains("is a key, so at most one object matches", finding.Message);
    }

    [Theory]
    [InlineData("var car = cars.First(c => c.Colour == colour);")]
    [InlineData("var order = orders.First(o => o.CustomerId == id);")]
    [InlineData("var car = cars.First();")]
    [InlineData("var car = cars.Single(c => c.Id == id);")]
    [InlineData("var car = cars.First(c => c.Id == id || c.Colour == colour);")]
    [InlineData("var car = cars.Last(c => c.Id == id);")]
    [InlineData("var car = cars.First(c => c.Id != id);")]
    [InlineData("var car = cars.Where(c => c.Id == id).ToList();")]
    public void Apply_ignores_lookups_that_are_not_first_on_a_key(string statement)
    {
        Assert.Empty(Run(statement));
    }

    [Theory]
    [InlineData("cars[0].SteeringWheels.SingleOrDefault().Turn();", "Single")]
    [InlineData("var wheel = cars[0].SteeringWheels.SingleOrDefault()!;", "Single")]
    [InlineData("var car = (await db.Cars.SingleOrDefaultAsync())!;", "SingleAsync")]
    [InlineData("var wheel = cars[0].SteeringWheels.SingleOrDefault(); wheel.Turn();", "Single")]
    [InlineData("var colour = cars.FirstOrDefault(c => c.Id == id)!.Colour;", "Single")]
    public void Apply_reports_an_or_default_result_used_as_if_present(string statements, string replacement)
    {
        var finding = Assert.Single(Run(statements));
        Assert.Equal(replacement, finding.Replacement);
        Assert.Contains("used as if it is always there", finding.Message);
    }

    [Theory]
    [InlineData("var car = cars.FirstOrDefault(c => c.Colour == colour)!;", "use `Single` if exactly one object can match, or `First`")]
    [InlineData("var car = cars.Find(c => c.Colour == colour)!;", "use `Single` with the same condition")]
    [InlineData("var car = cars.FirstOrDefault(c => c.Colour == colour); Use(car.Colour);", "use `Single` if exactly one object can match, or `First`")]
    public void Apply_reports_first_or_default_and_find_used_as_if_present_without_a_replacement(string statements, string advice)
    {
        var finding = Assert.Single(Run(statements));
        Assert.Null(finding.Replacement);
        Assert.Contains(advice, finding.Message);
    }

    [Theory]
    [InlineData("cars[0].SteeringWheels.SingleOrDefault()?.Turn();")]
    [InlineData("var wheel = cars[0].SteeringWheels.SingleOrDefault(); if (wheel is null) return; wheel.Turn();")]
    [InlineData("var wheel = cars[0].SteeringWheels.SingleOrDefault(); if (wheel != null) wheel.Turn();")]
    [InlineData("var wheel = cars[0].SteeringWheels.SingleOrDefault(); Use(wheel);")]
    [InlineData("var wheel = cars[0].SteeringWheels.SingleOrDefault(); ArgumentNullException.ThrowIfNull(wheel); wheel.Turn();")]
    [InlineData("var wheel = cars[0].SteeringWheels.SingleOrDefault(); wheel = new Wheel(); wheel.Turn();")]
    [InlineData("var wheel = cars[0].SteeringWheels.SingleOrDefault() ?? new Wheel(); wheel.Turn();")]
    [InlineData("var next = ids.FirstOrDefault(i => i > 5) + 1;")]
    [InlineData("var car = cars.LastOrDefault()!;")]
    [InlineData("var wheel = cars[0].SteeringWheels.Single(); wheel.Turn();")]
    public void Apply_ignores_or_default_results_that_are_checked_or_not_used(string statements)
    {
        Assert.Empty(Run(statements));
    }

    [Fact]
    public void Apply_ignores_test_files()
    {
        Assert.Empty(Run("var car = cars.First(c => c.Id == id);", "CarRepositoryTests.cs"));
    }

    internal static IReadOnlyList<Finding> Run(string statements, string path = "Repo.cs")
    {
        var ctx = MatchFixtures.Context(
            $$"""
            using System;
            using System.Collections.Generic;
            using System.Linq;
            using System.Threading.Tasks;
            using Microsoft.EntityFrameworkCore;

            {{EfCoreStubs.Source}}

            class Wheel
            {
                public void Turn()
                {
                }
            }

            class Car
            {
                public int Id { get; set; }

                public int CarId { get; set; }

                public string Colour { get; set; } = "";

                public List<Wheel> SteeringWheels { get; } = [];
            }

            class Order
            {
                public int Id { get; set; }

                public int CustomerId { get; set; }
            }

            class AppDb : DbContext
            {
                public DbSet<Car> Cars { get; set; } = null!;
            }

            class C
            {
                async Task M(List<Car> cars, List<Order> orders, List<int> ids, AppDb db, int id, string colour)
                {
                    {{statements}}
                }

                static void Use(object? value)
                {
                }
            }
            """,
            path: path);
        PreferSinglePattern.Apply(ctx, MatchFixtures.Id);
        return ctx.Findings;
    }
}
