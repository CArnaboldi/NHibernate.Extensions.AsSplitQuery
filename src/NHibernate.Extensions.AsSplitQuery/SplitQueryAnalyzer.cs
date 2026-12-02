using System.Linq.Expressions;
using NHibernate.Linq;

namespace NHibernate.Extensions.AsSplitQuery;

/// <summary>
/// Reads the caller's query against an allow-list of operators, builds the tree of fetched properties and the root
/// query, and refuses every shape a split query cannot reproduce before any SQL runs.
/// </summary>
internal static class SplitQueryAnalyzer
{
    private static readonly HashSet<string> _rootOperators = new()
    {
        nameof(Queryable.Where), nameof(Queryable.OrderBy), nameof(Queryable.OrderByDescending), nameof(Queryable.ThenBy),
        nameof(Queryable.ThenByDescending), nameof(Queryable.Skip), nameof(Queryable.Take), nameof(Queryable.Distinct),
    };

    public static SplitQueryShape Analyze(IQueryable query)
    {
        var calls = _callsInSourceOrder(query.Expression, out var source);
        _ensureStatefulSession(query.Provider);

        var topLevel = new List<FetchNode>();
        FetchNode? chain = null;
        foreach (var call in calls)
            chain = _readCall(call, topLevel, chain);

        var collections = _collections(topLevel);
        _ensureOwnerQueriesArePossible(collections, query.Provider);
        return new SplitQueryShape(_rootExpression(source, calls), query.Provider, source, collections, _takes(calls));
    }

    private static bool _takes(List<MethodCallExpression> calls)
        => calls.Any(c => c.Method.DeclaringType == typeof(Queryable) && c.Method.Name == nameof(Queryable.Take));

    /// <summary>
    /// A query on the owners of a collection needs a query source of their type, which only NHibernate's default
    /// provider can give (through the session it carries).
    /// </summary>
    private static void _ensureOwnerQueriesArePossible(List<FetchNode> collections, IQueryProvider provider)
    {
        if (provider is DefaultQueryProvider) return;
        var collection = collections.Find(c => c.RequiresOwnerQuery);
        if (collection == null) return;
        throw new NotSupportedException(
            $"AsSplitQuery() loads '{collection.OwnerType.Name}.{collection.Member.Name}' by querying its owners as entities, which requires NHibernate's default LINQ provider; this query uses '{provider.GetType().FullName}'.");
    }

    private static List<MethodCallExpression> _callsInSourceOrder(Expression expression, out ConstantExpression source)
    {
        var calls = new List<MethodCallExpression>();
        while (expression is MethodCallExpression call)
        {
            calls.Add(call);
            expression = call.Arguments[0];
        }
        calls.Reverse();

        if (expression is not ConstantExpression { Value: IQueryable { Provider: INhQueryProvider } } constant)
            throw new NotSupportedException("AsSplitQuery() requires a query created by ISession.Query<T>().");
        // NHibernate runs every query built on a collection's provider as a filter of that collection, the queries
        // on the owners below the roots included.
        if (((IQueryable)constant.Value).Provider is DefaultQueryProvider { Collection: not null })
            throw new NotSupportedException(
                "AsSplitQuery() does not support a query on a collection; query its elements from the session instead, such as session.Query<TElement>().Where(...).");
        source = constant;
        return calls;
    }

    private static void _ensureStatefulSession(IQueryProvider provider)
    {
        // The collection queries fill the roots' collections only because every query of a session returns the
        // same instances: that takes the identity map of a stateful session.
        if (provider is DefaultQueryProvider { Session: IStatelessSession })
            throw new NotSupportedException("AsSplitQuery() requires a stateful ISession: a stateless session does not share entity instances between queries.");
    }

    /// <summary>Validates one operator; a fetch extends the tree and returns the node its chain has reached.</summary>
    private static FetchNode? _readCall(MethodCallExpression call, List<FetchNode> topLevel, FetchNode? chain)
    {
        var method = call.Method;
        if (_isFetch(call))
            return _readFetch(call, topLevel, chain);
        if (method.DeclaringType == typeof(Queryable) && _rootOperators.Contains(method.Name))
            return chain;
        throw new NotSupportedException(
            $"AsSplitQuery() does not support the '{method.Name}' operator. Before AsSplitQuery() use only Where, OrderBy, OrderByDescending, ThenBy, ThenByDescending, Skip, Take, Distinct, Fetch, FetchMany, ThenFetch and ThenFetchMany.");
    }

    private static FetchNode _readFetch(MethodCallExpression call, List<FetchNode> topLevel, FetchNode? chain)
    {
        var selector = (LambdaExpression)((UnaryExpression)call.Arguments[1]).Operand;
        if (selector.Body is not MemberExpression member || member.Expression != selector.Parameters[0])
            throw new NotSupportedException(
                $"AsSplitQuery() requires fetch selectors that access a mapped property directly, such as o => o.Lines; found '{selector}'.");
        // NHibernate would join such a collection into the root query, where paging cuts it.
        if (!_isCollectionFetch(call) && _isCollectionType(selector.ReturnType))
            throw new NotSupportedException(
                $"AsSplitQuery() fetches collections only with FetchMany or ThenFetchMany; '{member.Member.DeclaringType!.Name}.{member.Member.Name}' is a collection fetched with Fetch or ThenFetch.");

        var siblings = _startsChain(call) ? topLevel : chain!.Children;
        var existing = siblings.Find(n => n.Member == member.Member);
        if (existing != null) return existing;

        var node = new FetchNode(selector, member.Member, _isCollectionFetch(call), call.Method.GetGenericArguments()[^1],
            _startsChain(call) ? null : chain);
        siblings.Add(node);
        return node;
    }

    /// <summary>
    /// The caller's expression without the fetch chains that reach a collection: a chain is cut at its first
    /// collection, the reference-only prefix before it stays in the root query.
    /// </summary>
    private static Expression _rootExpression(ConstantExpression source, List<MethodCallExpression> calls)
    {
        Expression current = source;
        var chainReachedCollection = false;
        foreach (var call in calls)
        {
            if (_isFetch(call))
            {
                if (_startsChain(call)) chainReachedCollection = false;
                chainReachedCollection |= _isCollectionFetch(call);
                if (chainReachedCollection) continue;
            }
            current = call.Update(null, call.Arguments.Skip(1).Prepend(current));
        }
        return current;
    }

    private static List<FetchNode> _collections(List<FetchNode> topLevel)
    {
        var collections = new List<FetchNode>();
        _addCollections(topLevel, collections);
        return collections;
    }

    private static void _addCollections(List<FetchNode> nodes, List<FetchNode> collections)
    {
        foreach (var node in nodes)
        {
            if (node.IsCollection) collections.Add(node);
            _addCollections(node.Children, collections);
        }
    }

    // FetchLazyProperties belongs to the same class but fetches no association: it is refused as any other operator.
    private static bool _isFetch(MethodCallExpression call)
        => call.Method.DeclaringType == typeof(EagerFetchingExtensionMethods)
           && call.Method.Name != nameof(EagerFetchingExtensionMethods.FetchLazyProperties);

    // Strings and binary values are enumerable but map to columns.
    private static bool _isCollectionType(System.Type type)
        => type != typeof(string) && type != typeof(byte[]) && typeof(System.Collections.IEnumerable).IsAssignableFrom(type);

    private static bool _startsChain(MethodCallExpression call)
        => call.Method.Name is nameof(EagerFetchingExtensionMethods.Fetch) or nameof(EagerFetchingExtensionMethods.FetchMany);

    private static bool _isCollectionFetch(MethodCallExpression call)
        => call.Method.Name is nameof(EagerFetchingExtensionMethods.FetchMany) or nameof(EagerFetchingExtensionMethods.ThenFetchMany);
}
