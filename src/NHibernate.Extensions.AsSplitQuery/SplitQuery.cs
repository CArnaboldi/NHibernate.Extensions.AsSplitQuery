namespace NHibernate.Extensions.AsSplitQuery;

/// <summary>
/// A query whose collection fetches run as separate queries. It offers only terminal methods: an operator written
/// after <see cref="NHibernateLinqExtensions.AsSplitQuery{T}"/> does not compile instead of running in memory.
/// Counts, <c>Any</c> and projections belong to the plain query.
/// </summary>
/// <typeparam name="T">The root entity type.</typeparam>
public sealed class SplitQuery<T>
{
    private readonly SplitQueryShape _shape;

    internal SplitQuery(IQueryable<T> query)
    {
        _shape = SplitQueryAnalyzer.Analyze(query);
    }

    /// <summary>Executes the query and returns the roots, in query order, with their fetched collections loaded.</summary>
    public List<T> ToList()
    {
        var roots = _shape.Provider.CreateQuery<T>(_shape.RootExpression).ToList();
        SplitQueryExecutor.LoadCollections(_shape, roots.Cast<object>().ToList());
        return roots;
    }
}
