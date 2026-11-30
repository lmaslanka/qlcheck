using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Tests;

public sealed class LookupsTests
{
    [Theory]
    [InlineData("people.First()", "First")]
    [InlineData("people.First(p => p.Id == 1)", "First")]
    [InlineData("people.FirstOrDefault()", "FirstOrDefault")]
    [InlineData("people.Single(p => p.Id == 1)", "Single")]
    [InlineData("people.SingleOrDefault()", "SingleOrDefault")]
    [InlineData("people.Last()", "Last")]
    [InlineData("people.LastOrDefault()", "LastOrDefault")]
    [InlineData("query.First()", "First")]
    [InlineData("db.People.FirstAsync(p => p.Id == 1)", "First")]
    [InlineData("db.People.SingleOrDefaultAsync()", "SingleOrDefault")]
    [InlineData("people.Find(p => p.Id == 1)", "Find")]
    [InlineData("Array.Find(array, p => p.Id == 1)", "Find")]
    [InlineData("db.People.Find(1)", "Find")]
    [InlineData("db.People.FindAsync(1)", "Find")]
    [InlineData("db.Find(typeof(Person), 1)", "Find")]
    public void Kind_classifies_lookups_by_symbol(string expression, string expected)
    {
        var (ctx, value) = Expression(expression);
        Assert.Equal(expected, Lookups.Kind(ctx.Model, Assert.IsType<InvocationExpressionSyntax>(value))?.ToString());
    }

    [Theory]
    [InlineData("shelf.First()")]
    [InlineData("shelf.Find(1)")]
    [InlineData("people.Where(p => p.Id == 1)")]
    [InlineData("people.Any()")]
    public void Kind_ignores_other_calls(string expression)
    {
        var (ctx, value) = Expression(expression);
        Assert.Null(Lookups.Kind(ctx.Model, Assert.IsType<InvocationExpressionSyntax>(value)));
    }

    [Theory]
    [InlineData("people.FirstOrDefault()", "people.FirstOrDefault()")]
    [InlineData("(people.SingleOrDefault())", "people.SingleOrDefault()")]
    [InlineData("await db.People.SingleOrDefaultAsync()", "db.People.SingleOrDefaultAsync()")]
    [InlineData("people.Find(p => p.Id == 1)", "people.Find(p => p.Id == 1)")]
    [InlineData("found", "people.FirstOrDefault(p => p.Id == 2)")]
    public void Result_follows_an_expression_to_an_or_default_lookup(string expression, string expected)
    {
        var (ctx, value) = Expression(expression);
        Assert.Equal(expected, Lookups.Result(ctx.Model, value)?.ToString());
    }

    [Theory]
    [InlineData("people.First()")]
    [InlineData("people.Count")]
    [InlineData("reassigned")]
    public void Result_is_null_for_anything_else(string expression)
    {
        var (ctx, value) = Expression(expression);
        Assert.Null(Lookups.Result(ctx.Model, value));
    }

    [Theory]
    [InlineData("Person", "Id", true)]
    [InlineData("Person", "PersonId", true)]
    [InlineData("Person", "Code", true)]
    [InlineData("Person", "Name", false)]
    [InlineData("Order", "CustomerId", false)]
    [InlineData("Order", "Id", true)]
    public void IsKey_accepts_id_type_id_and_key_attribute(string typeName, string propertyName, bool expected)
    {
        var (ctx, _) = Expression("people.Count");
        var type = ctx.Model.Compilation.GetTypeByMetadataName(typeName)!;
        var property = type.GetMembers(propertyName).OfType<IPropertySymbol>().Single();
        Assert.Equal(expected, Lookups.IsKey(type, property));
    }

    private static (WalkContext Ctx, ExpressionSyntax Value) Expression(string expression)
    {
        var ctx = MatchFixtures.Context($$"""
            using System;
            using System.Collections.Generic;
            using System.ComponentModel.DataAnnotations;
            using System.Linq;
            using System.Threading.Tasks;
            using Microsoft.EntityFrameworkCore;

            {{EfCoreStubs.Source}}

            class Person
            {
                public int Id { get; set; }

                public int PersonId { get; set; }

                [Key]
                public string Code { get; set; } = "";

                public string Name { get; set; } = "";
            }

            class Order
            {
                public int Id { get; set; }

                public int CustomerId { get; set; }
            }

            class Shelf
            {
                public Person First() => new();

                public Person? Find(int id) => null;
            }

            class AppDb : DbContext
            {
                public DbSet<Person> People { get; set; } = null!;
            }

            class C
            {
                async Task M(List<Person> people, Person[] array, IQueryable<Person> query, AppDb db, Shelf shelf)
                {
                    var found = people.FirstOrDefault(p => p.Id == 2);
                    var reassigned = people.FirstOrDefault();
                    reassigned = new Person();
                    var probe = {{expression}};
                }
            }
            """);
        var probe = ctx.Tree.GetRoot().DescendantNodes().OfType<VariableDeclaratorSyntax>().Single(d => d.Identifier.Text == "probe");
        return (ctx, probe.Initializer!.Value);
    }
}
