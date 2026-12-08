using Qlcheck.Languages.CSharp.Catalog;
using Qlcheck.Languages.CSharp.Catalog.Dataflow;

namespace Qlcheck.Tests;

// sql-injection's EF Core sinks: the string-taking raw-SQL methods are sinks, the FormattableString ones are not
// (each `{value}` becomes a DbParameter).
public class EfRawSqlSinkTests
{
    [Theory]
    [InlineData("db.Set.FromSqlRaw(\"SELECT * FROM T WHERE Id = \" + id);", "FromSqlRaw")]
    [InlineData("db.Database.ExecuteSqlRaw(\"DELETE FROM T WHERE Id = \" + id);", "ExecuteSqlRaw")]
    [InlineData("db.Database.ExecuteSqlRawAsync(\"DELETE FROM T WHERE Id = \" + id);", "ExecuteSqlRawAsync")]
    [InlineData("db.Database.SqlQueryRaw<int>(\"SELECT Id FROM T WHERE Name = \" + id);", "SqlQueryRaw")]
    public void A_raw_sql_method_is_a_sink(string body, string method)
    {
        var finding = Assert.Single(Run(body));

        Assert.Contains($".{method}(sql)`", finding.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("db.Set.FromSql($\"SELECT * FROM T WHERE Id = {id}\");")]
    [InlineData("db.Set.FromSqlInterpolated($\"SELECT * FROM T WHERE Id = {id}\");")]
    [InlineData("db.Database.ExecuteSql($\"DELETE FROM T WHERE Id = {id}\");")]
    [InlineData("db.Database.ExecuteSqlInterpolated($\"DELETE FROM T WHERE Id = {id}\");")]
    [InlineData("db.Database.SqlQuery<int>($\"SELECT Id FROM T WHERE Name = {id}\");")]
    [InlineData("db.Database.SqlQueryRaw<int>(\"SELECT Id FROM T WHERE Name = {0}\", id);")]
    public void Parameterized_sql_is_not_a_sink(string body)
    {
        Assert.Empty(Run(body));
    }

    private static IReadOnlyList<Finding> Run(string body)
    {
        var source = $$"""
            using Microsoft.EntityFrameworkCore;

            public class Row { }

            public class Db : DbContext
            {
                public DbSet<Row> Set { get; } = null!;
            }

            public class R
            {
                public void M(Db db, string id)
                {
                    {{body}}
                }
            }

            {{EfCoreStubs.Source}}
            """;
        var ctx = MatchFixtures.Context(source);
        TaintFlowMatch.Report(ctx, MatchFixtures.Id, TaintEngine.Rows.Single(row => row.Id == "sql-injection").Taint!);
        return ctx.Findings;
    }
}
