using NHibernate.Linq;
using System.Linq;

namespace NHibernate.Extensions.AsSplitQuery;

/// <summary>
/// Provides extension methods for NHibernate LINQ queries to enable split query execution.
/// </summary>
public static class NHibernateLinqExtensions
{
    /// <summary>
    /// Configures the query to load each eagerly fetched collection with a separate database query
    /// instead of a join, which avoids the cartesian product a multi-collection fetch produces.
    /// Similar to Entity Framework Core's AsSplitQuery().
    /// </summary>
    /// <typeparam name="T">The entity type being queried.</typeparam>
    /// <param name="query">The query to configure. Calling this twice is harmless.</param>
    /// <returns>A query that will execute using split queries for eager-loaded collections.</returns>
    /// <example>
    /// <code>
    /// var orders = await session.Query&lt;Order&gt;()
    ///     .Where(o => o.OrderDate > DateTime.Now.AddMonths(-1))
    ///     .FetchMany(o => o.OrderItems)
    ///     .ThenFetchMany(i => i.Tags)
    ///     .AsSplitQuery()
    ///     .Skip(20)
    ///     .Take(10)
    ///     .ToListAsync();
    /// </code>
    /// </example>
    /// <remarks>
    /// <para>
    /// <b>What it changes:</b> the root query runs without its collection fetches, then one query per
    /// collection level loads the children filtered by their parents' identifiers, and the
    /// collections are hydrated and registered with the session as initialized. Paging therefore
    /// applies to root entities rather than to joined rows, and the session still flushes normally.
    /// </para>
    /// <para>
    /// <b>What it does not change:</b> fetches of single-valued references (Fetch, ThenFetch) stay in
    /// the root query, and a query returning a scalar or a projection is executed unchanged.
    /// </para>
    /// <para>
    /// <b>Requirements.</b> A collection can only be split when it is a one-to-many mapped as a set,
    /// bag or list, the association is bidirectional, and the foreign key is a single column. A
    /// mapping whose result a separate child query cannot reproduce — order-by, a where fragment, an
    /// index column, many-to-many, element collections, composite keys — is rejected with a
    /// <see cref="System.NotSupportedException"/> naming the collection, rather than silently
    /// hydrated with different contents.
    /// </para>
    /// <para>
    /// <b>Collections already loaded</b> in the session are left untouched, including any unflushed
    /// changes they carry.
    /// </para>
    /// <para>
    /// <b>Batching.</b> Parent identifiers are split into batches of
    /// <see cref="AsSplitQueryOptions.ParentIdBatchSize"/> so that a large result set never produces
    /// an IN clause wider than the database accepts.
    /// </para>
    /// <para>
    /// <b>Thread safety.</b> The internal reflection caches are concurrent. An ISession is not
    /// thread-safe and this extension does not make it one.
    /// </para>
    /// </remarks>
    public static IQueryable<T> AsSplitQuery<T>(this IQueryable<T> query)
    {
        if (query.Provider is SplitQueryProvider)
            return query;

        var provider = new SplitQueryProvider((INhQueryProvider)query.Provider);
        return provider.CreateQuery<T>(query.Expression);
    }
}
