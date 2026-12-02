using NHibernate.Linq;

namespace NHibernate.Extensions.AsSplitQuery;

/// <summary>
/// A query whose collection fetches run as separate queries. It offers only terminal methods: an operator written
/// after <see cref="NHibernateLinqExtensions.AsSplitQuery{T}"/> does not compile instead of running in memory.
/// Counts, <c>Any</c> and projections belong to the plain query.
/// </summary>
/// <typeparam name="T">The root entity type.</typeparam>
public sealed class SplitQuery<T>
{
    private const string NoElements = "Sequence contains no elements";
    private const string MoreThanOneElement = "Sequence contains more than one element";

    private readonly SplitQueryShape _shape;

    internal SplitQuery(IQueryable<T> query)
    {
        _shape = SplitQueryAnalyzer.Analyze(query);
    }

    /// <summary>Executes the query and returns the roots, in query order, with their fetched collections loaded.</summary>
    public List<T> ToList()
    {
        var roots = _rootQuery().ToList();
        SplitQueryExecutor.LoadCollections(_shape, roots.Cast<object>().ToList());
        return roots;
    }

    /// <inheritdoc cref="ToList"/>
    public async Task<List<T>> ToListAsync(CancellationToken cancellationToken = default)
    {
        var roots = await _rootQuery().ToListAsync(cancellationToken).ConfigureAwait(false);
        await SplitQueryExecutor.LoadCollectionsAsync(_shape, roots.Cast<object>().ToList(), cancellationToken).ConfigureAwait(false);
        return roots;
    }

    /// <summary>The first root with its collections; throws <see cref="InvalidOperationException"/> when there is none.</summary>
    /// <remarks>
    /// The single-result methods read at most two roots, unless the query has a <c>Take</c> of its own: then they
    /// read the roots that <c>Take</c> allows and pick in memory.
    /// </remarks>
    public T First() => _withCollections(_pick(_candidates(1).ToList(), single: false, orDefault: false))!;

    /// <summary>The first root with its collections, or <c>default</c> when there is none.</summary>
    /// <remarks><inheritdoc cref="First" path="/remarks"/></remarks>
    public T? FirstOrDefault() => _withCollections(_pick(_candidates(1).ToList(), single: false, orDefault: true));

    /// <summary>The only root with its collections; throws <see cref="InvalidOperationException"/> when there is none or more than one.</summary>
    /// <remarks><inheritdoc cref="First" path="/remarks"/></remarks>
    public T Single() => _withCollections(_pick(_candidates(2).ToList(), single: true, orDefault: false))!;

    /// <summary>The only root with its collections, or <c>default</c> when there is none; throws when there is more than one.</summary>
    /// <remarks><inheritdoc cref="First" path="/remarks"/></remarks>
    public T? SingleOrDefault() => _withCollections(_pick(_candidates(2).ToList(), single: true, orDefault: true));

    /// <inheritdoc cref="First"/>
    public async Task<T> FirstAsync(CancellationToken cancellationToken = default)
        => (await _pickAsync(1, single: false, orDefault: false, cancellationToken).ConfigureAwait(false))!;

    /// <inheritdoc cref="FirstOrDefault"/>
    public Task<T?> FirstOrDefaultAsync(CancellationToken cancellationToken = default)
        => _pickAsync(1, single: false, orDefault: true, cancellationToken);

    /// <inheritdoc cref="Single"/>
    public async Task<T> SingleAsync(CancellationToken cancellationToken = default)
        => (await _pickAsync(2, single: true, orDefault: false, cancellationToken).ConfigureAwait(false))!;

    /// <inheritdoc cref="SingleOrDefault"/>
    public Task<T?> SingleOrDefaultAsync(CancellationToken cancellationToken = default)
        => _pickAsync(2, single: true, orDefault: true, cancellationToken);

    /// <summary>
    /// Registers the root query in the session's batch of futures, so that it shares a round trip with the other
    /// futures of the session (a count, for instance). The collections load when the result is first read.
    /// </summary>
    public SplitFuture<T> ToFuture() => new(_shape, _rootQuery().ToFuture());

    private IQueryable<T> _rootQuery() => _shape.Provider.CreateQuery<T>(_shape.RootExpression);

    /// <summary>
    /// The roots a single-result method looks at: the first <paramref name="count"/>, or all those of the caller's
    /// own <c>Take</c>, which a further <c>Take</c> would replace instead of narrowing.
    /// </summary>
    private IQueryable<T> _candidates(int count) => _shape.CallerTakes ? _rootQuery() : _rootQuery().Take(count);

    private async Task<T?> _pickAsync(int take, bool single, bool orDefault, CancellationToken cancellationToken)
    {
        var roots = await _candidates(take).ToListAsync(cancellationToken).ConfigureAwait(false);
        var root = _pick(roots, single, orDefault);
        if (root != null)
            await SplitQueryExecutor.LoadCollectionsAsync(_shape, new object[] { root }, cancellationToken).ConfigureAwait(false);
        return root;
    }

    // Same outcomes and messages as System.Linq for an empty or a multiple result.
    private static T? _pick(List<T> roots, bool single, bool orDefault)
    {
        if (roots.Count == 0) return orDefault ? default : throw new InvalidOperationException(NoElements);
        if (single && roots.Count > 1) throw new InvalidOperationException(MoreThanOneElement);
        return roots[0];
    }

    private T? _withCollections(T? root)
    {
        if (root != null) SplitQueryExecutor.LoadCollections(_shape, new object[] { root });
        return root;
    }
}
