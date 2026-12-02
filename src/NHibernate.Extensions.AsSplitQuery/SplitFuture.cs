namespace NHibernate.Extensions.AsSplitQuery;

/// <summary>
/// The result of <see cref="SplitQuery{T}.ToFuture"/>: the roots are part of the session's batch of futures, the
/// collections load on the first read. Read it once; later reads return the same roots without new queries.
/// </summary>
/// <typeparam name="T">The root entity type.</typeparam>
public sealed class SplitFuture<T>
{
    private readonly SplitQueryShape _shape;
    private readonly IFutureEnumerable<T> _roots;
    private List<T>? _loaded;

    internal SplitFuture(SplitQueryShape shape, IFutureEnumerable<T> roots)
    {
        _shape = shape;
        _roots = roots;
    }

    /// <summary>Sends the pending futures of the session, then loads the collections of the roots.</summary>
    public IEnumerable<T> GetEnumerable()
    {
        if (_loaded != null) return _loaded;
        var roots = _roots.GetEnumerable().ToList();
        SplitQueryExecutor.LoadCollections(_shape, roots.Cast<object>().ToList());
        return _loaded = roots;
    }

    /// <inheritdoc cref="GetEnumerable"/>
    public async Task<IEnumerable<T>> GetEnumerableAsync(CancellationToken cancellationToken = default)
    {
        if (_loaded != null) return _loaded;
        var roots = (await _roots.GetEnumerableAsync(cancellationToken).ConfigureAwait(false)).ToList();
        await SplitQueryExecutor.LoadCollectionsAsync(_shape, roots.Cast<object>().ToList(), cancellationToken).ConfigureAwait(false);
        return _loaded = roots;
    }
}
