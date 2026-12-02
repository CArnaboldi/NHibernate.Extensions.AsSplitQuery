using System.Linq.Expressions;
using NHibernate.Linq;

namespace NHibernate.Extensions.AsSplitQuery;

/// <summary>
/// What the analysis of a query found: the root query to run, the provider that carries the caller's options, the
/// query source the collection queries start from, and the fetched collections.
/// </summary>
internal sealed class SplitQueryShape
{
    public SplitQueryShape(Expression rootExpression, DefaultQueryProvider provider, ConstantExpression source, IReadOnlyList<FetchNode> collections,
        bool callerTakes)
    {
        RootExpression = rootExpression;
        Provider = provider;
        Source = source;
        Collections = collections;
        CallerTakes = callerTakes;
    }

    /// <summary>
    /// True when the caller's query has a <c>Take</c> of its own. NHibernate keeps only the last <c>Take</c> of a
    /// query, so no other may be added after it.
    /// </summary>
    public bool CallerTakes { get; }

    /// <summary>The caller's query without the fetch chains that contain a collection.</summary>
    public Expression RootExpression { get; }

    public DefaultQueryProvider Provider { get; }

    public ConstantExpression Source { get; }

    /// <summary>Every fetched collection, parents before children.</summary>
    public IReadOnlyList<FetchNode> Collections { get; }
}
