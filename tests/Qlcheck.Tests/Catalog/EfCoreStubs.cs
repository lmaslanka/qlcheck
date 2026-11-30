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

            public class DbContext
            {
                public virtual object? Find(Type entityType, params object?[] keyValues) => null;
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
            }
        }
        """;
}
