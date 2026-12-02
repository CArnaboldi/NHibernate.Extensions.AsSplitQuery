namespace NHibernate.Extensions.AsSplitQuery;

/// <summary>
/// Entry point of the library: turns an NHibernate LINQ query with collection fetches into a split query.
/// </summary>
public static class NHibernateLinqExtensions
{
    /// <summary>
    /// Loads the roots of <paramref name="query"/> with its filters, ordering and paging, then loads every fetched
    /// collection with a query of its own, filtered on the roots just loaded. Paging applies to the roots, sibling
    /// collections never multiply each other's rows, and NHibernate itself populates every collection.
    /// </summary>
    /// <remarks>
    /// Call it last, after <c>Skip</c>/<c>Take</c>, and finish with one of the methods of <see cref="SplitQuery{T}"/>.
    /// Before it the query may use <c>Where</c>, <c>OrderBy</c>, <c>OrderByDescending</c>, <c>ThenBy</c>,
    /// <c>ThenByDescending</c>, <c>Skip</c>, <c>Take</c>, <c>Distinct</c>, <c>Fetch</c>, <c>FetchMany</c>,
    /// <c>ThenFetch</c> and <c>ThenFetchMany</c>; any other operator is refused with a
    /// <see cref="NotSupportedException"/> thrown by this method, before any SQL runs.
    /// </remarks>
    /// <example>
    /// <code>
    /// var page = await session.Query&lt;Order&gt;()
    ///     .Where(o => o.Customer.Country == "IT")
    ///     .OrderBy(o => o.Id)
    ///     .FetchMany(o => o.Lines).ThenFetchMany(l => l.Components)
    ///     .FetchMany(o => o.Notes)
    ///     .Skip(50).Take(50)
    ///     .AsSplitQuery()
    ///     .ToListAsync();
    /// </code>
    /// </example>
    /// <exception cref="NotSupportedException">The query uses an operator or a source a split query cannot reproduce.</exception>
    public static SplitQuery<T> AsSplitQuery<T>(this IQueryable<T> query)
    {
        ArgumentNullException.ThrowIfNull(query);
        return new SplitQuery<T>(query);
    }
}
