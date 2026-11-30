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
