using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class DynamicSqlPatternTests
{
    [Theory]
    [InlineData("var q = db.Orders.FromSqlRaw($\"SELECT * FROM Orders WHERE Name = '{name}'\");", "$\"SELECT")]
    [InlineData("db.Database.ExecuteSqlRaw(\"DELETE FROM Orders WHERE Id = \" + id);", "\"DELETE")]
    [InlineData("_ = db.Database.ExecuteSqlRawAsync($\"DELETE FROM Orders WHERE Id = {id}\");", "$\"DELETE")]
    [InlineData("var q = db.Database.SqlQueryRaw<int>(string.Format(\"SELECT Id FROM {0}\", name));", "string.Format")]
    [InlineData("var sql = $\"DELETE FROM Orders WHERE Id = {id}\"; db.Database.ExecuteSqlRaw(sql);", "sql);")]
    [InlineData("Unbound.FromSqlRaw($\"SELECT {name}\");", "$\"SELECT {name}")]
    public void Apply_reports_sql_text_built_from_values(string statements, string reported)
    {
        var (source, findings) = Run(statements);

        Assert.Equal(MatchFixtures.ColumnOfLast(source, reported), Assert.Single(findings).Column);
    }

    [Theory]
    [InlineData("var q = db.Orders.FromSqlRaw(\"SELECT * FROM Orders\");")]
    [InlineData("db.Database.ExecuteSqlRaw(Prefix + \"Orders\");")]
    [InlineData("db.Database.ExecuteSqlRaw($\"DELETE FROM {Table}\");")]
    [InlineData("var q = db.Orders.FromSql($\"SELECT * FROM Orders WHERE Name = {name}\");")]
    [InlineData("db.Database.ExecuteSqlRaw(name, id);")]
    [InlineData("var sql = $\"DELETE FROM Orders WHERE Id = {id}\"; sql = \"DELETE FROM Orders\"; db.Database.ExecuteSqlRaw(sql);")]
    [InlineData("Other.ExecuteSqlRaw($\"DELETE {id}\");")]
    public void Apply_skips_constant_text_parameters_reassigned_locals_and_other_methods(string statements)
    {
        Assert.Empty(Run(statements).Findings);
    }

    private static (string Source, IReadOnlyList<Finding> Findings) Run(string statements)
    {
        var source = $$"""
            using Microsoft.EntityFrameworkCore;

            class Order { public int Id { get; set; } }

            class ShopContext : DbContext
            {
                public DbSet<Order> Orders { get; set; } = null!;
            }

            static class Other
            {
                public static int ExecuteSqlRaw(string sql) => 0;
            }

            class Repository
            {
                const string Prefix = "DELETE FROM ";
                const string Table = "Orders";

                void M(ShopContext db, string name, int id)
                {
                    {{statements}}
                }
            }

            {{EfCoreStubs.Source}}
            """;
        var ctx = MatchFixtures.Context(source);
        DynamicSqlPattern.Apply(ctx, MatchFixtures.Id);
        return (source, ctx.Findings);
    }
}
