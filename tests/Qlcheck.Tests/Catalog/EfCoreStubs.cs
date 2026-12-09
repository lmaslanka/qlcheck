namespace Qlcheck.Tests;

// Minimal EF Core types for fixtures that need them: the platform references do not include EF Core.
internal static class EfCoreStubs
{
    internal const string Source = """
        namespace Microsoft.EntityFrameworkCore
        {
            using System;
            using System.Collections;
            using System.Collections.Generic;
            using System.Linq;
            using System.Linq.Expressions;
            using System.Threading;
            using System.Threading.Tasks;

            [AttributeUsage(AttributeTargets.Class)]
            public sealed class PrimaryKeyAttribute : Attribute
            {
                public PrimaryKeyAttribute(string propertyName, params string[] additionalPropertyNames) { }
            }

            public class DbContext
            {
                public virtual Infrastructure.DatabaseFacade Database => new();

                public virtual object? Find(Type entityType, params object?[] keyValues) => null;
            }

            public static class RelationalQueryableExtensions
            {
                public static IQueryable<T> FromSqlRaw<T>(this DbSet<T> source, string sql, params object[] parameters) where T : class => source;

                public static IQueryable<T> FromSql<T>(this DbSet<T> source, FormattableString sql) where T : class => source;

                public static IQueryable<T> FromSqlInterpolated<T>(this DbSet<T> source, FormattableString sql) where T : class => source;
            }

            public static class RelationalDatabaseFacadeExtensions
            {
                public static int ExecuteSqlRaw(this Infrastructure.DatabaseFacade databaseFacade, string sql, params object[] parameters) => 0;

                public static int ExecuteSqlRaw(this Infrastructure.DatabaseFacade databaseFacade, string sql, IEnumerable<object> parameters) => 0;

                public static Task<int> ExecuteSqlRawAsync(this Infrastructure.DatabaseFacade databaseFacade, string sql, params object[] parameters) => Task.FromResult(0);

                public static IQueryable<T> SqlQueryRaw<T>(this Infrastructure.DatabaseFacade databaseFacade, string sql, params object[] parameters) => Enumerable.Empty<T>().AsQueryable();

                public static int ExecuteSql(this Infrastructure.DatabaseFacade databaseFacade, FormattableString sql) => 0;

                public static int ExecuteSqlInterpolated(this Infrastructure.DatabaseFacade databaseFacade, FormattableString sql) => 0;

                public static Task<int> ExecuteSqlAsync(this Infrastructure.DatabaseFacade databaseFacade, FormattableString sql, CancellationToken cancellationToken = default) => Task.FromResult(0);

                public static IQueryable<T> SqlQuery<T>(this Infrastructure.DatabaseFacade databaseFacade, FormattableString sql) => Enumerable.Empty<T>().AsQueryable();
            }

            public abstract class DbSet<TEntity> : IQueryable<TEntity>
                where TEntity : class
            {
                public abstract Type ElementType { get; }

                public abstract Expression Expression { get; }

                public abstract IQueryProvider Provider { get; }

                public virtual TEntity? Find(params object?[] keyValues) => null;

                public virtual ValueTask<TEntity?> FindAsync(params object?[] keyValues) => default;

                public abstract IEnumerator<TEntity> GetEnumerator();

                IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
            }

            public static class EntityFrameworkQueryableExtensions
            {
                public static Task<T> FirstAsync<T>(this IQueryable<T> source, Expression<Func<T, bool>> predicate, CancellationToken cancellationToken = default) => Task.FromResult(source.First(predicate));

                public static Task<T?> FirstOrDefaultAsync<T>(this IQueryable<T> source, Expression<Func<T, bool>> predicate, CancellationToken cancellationToken = default) => Task.FromResult(source.FirstOrDefault(predicate));

                public static Task<T> SingleAsync<T>(this IQueryable<T> source, Expression<Func<T, bool>> predicate, CancellationToken cancellationToken = default) => Task.FromResult(source.Single(predicate));

                public static Task<T?> SingleOrDefaultAsync<T>(this IQueryable<T> source, CancellationToken cancellationToken = default) => Task.FromResult(source.SingleOrDefault());

                public static Task<T?> SingleOrDefaultAsync<T>(this IQueryable<T> source, Expression<Func<T, bool>> predicate, CancellationToken cancellationToken = default) => Task.FromResult(source.SingleOrDefault(predicate));

                public static Task<int> CountAsync<T>(this IQueryable<T> source, CancellationToken cancellationToken = default) => Task.FromResult(source.Count());

                public static Task<int> CountAsync<T>(this IQueryable<T> source, Expression<Func<T, bool>> predicate, CancellationToken cancellationToken = default) => Task.FromResult(source.Count(predicate));

                public static Task<long> LongCountAsync<T>(this IQueryable<T> source, CancellationToken cancellationToken = default) => Task.FromResult(source.LongCount());

                public static Task<bool> AnyAsync<T>(this IQueryable<T> source, CancellationToken cancellationToken = default) => Task.FromResult(source.Any());

                public static Task<bool> AnyAsync<T>(this IQueryable<T> source, Expression<Func<T, bool>> predicate, CancellationToken cancellationToken = default) => Task.FromResult(source.Any(predicate));
            }
        }

        namespace Microsoft.EntityFrameworkCore.Infrastructure
        {
            public class DatabaseFacade
            {
            }
        }

        namespace Microsoft.EntityFrameworkCore.Metadata.Builders
        {
            public class PropertyBuilder { }

            public class PropertyBuilder<TProperty> : PropertyBuilder { }

            public class EntityTypeBuilder<TEntity> where TEntity : class
            {
                public virtual PropertyBuilder<TProperty> Property<TProperty>(System.Linq.Expressions.Expression<System.Func<TEntity, TProperty>> propertyExpression) => new();
            }
        }

        namespace Microsoft.EntityFrameworkCore
        {
            using Microsoft.EntityFrameworkCore.Metadata.Builders;

            public static class RelationalPropertyBuilderExtensions
            {
                public static PropertyBuilder HasDefaultValue(this PropertyBuilder propertyBuilder, object? value) => propertyBuilder;

                public static PropertyBuilder<TProperty> HasDefaultValue<TProperty>(this PropertyBuilder<TProperty> propertyBuilder, object? value) => propertyBuilder;

                public static PropertyBuilder<TProperty> HasDefaultValueSql<TProperty>(this PropertyBuilder<TProperty> propertyBuilder, string? sql) => propertyBuilder;
            }
        }
        """;
}
