using System.Linq.Expressions;

namespace NHibernate.Extensions.AsSplitQuery;

/// <summary>
/// What the analysis of a query found: the root query to run, the provider that carries the caller's options, the
/// query source the collection queries start from, and the fetched collections.
/// </summary>
internal sealed class SplitQueryShape
{
    public SplitQueryShape(Expression rootExpression, IQueryProvider provider, ConstantExpression source, IReadOnlyList<FetchNode> collections)
    {
        RootExpression = rootExpression;
        Provider = provider;
        Source = source;
        Collections = collections;
    }

    /// <summary>The caller's query without the fetch chains that contain a collection.</summary>
    public Expression RootExpression { get; }

    public IQueryProvider Provider { get; }

    public ConstantExpression Source { get; }

    /// <summary>Every fetched collection, parents before children.</summary>
    public IReadOnlyList<FetchNode> Collections { get; }
}
