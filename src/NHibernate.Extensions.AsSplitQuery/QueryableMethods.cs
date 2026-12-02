using System.Linq.Expressions;
using System.Reflection;
using NHibernate.Linq;

namespace NHibernate.Extensions.AsSplitQuery;

/// <summary>
/// Builds calls to the public LINQ operators of .NET and NHibernate for element types known only at run time. The
/// generic definitions come from compile-checked lambdas, never from method names, so a renamed or removed operator
/// breaks the build instead of a query. This is the only class that closes generic methods or types.
/// </summary>
internal static class QueryableMethods
{
    private static readonly MethodInfo _where = _definition(() => Queryable.Where<object>(null!, (Expression<Func<object, bool>>)null!));
    private static readonly MethodInfo _select = _definition(() => Queryable.Select<object, object>(null!, (Expression<Func<object, object>>)null!));
    private static readonly MethodInfo _selectMany = _definition(() => Queryable.SelectMany<object, object>(null!, (Expression<Func<object, IEnumerable<object>>>)null!));
    private static readonly MethodInfo _any = _definition(() => Queryable.Any<object>(null!, (Expression<Func<object, bool>>)null!));    private static readonly MethodInfo _enumerableContains = _definition(() => Enumerable.Contains<object>(null!, null!));
    private static readonly MethodInfo _fetchMany = _definition(() => EagerFetchingExtensionMethods.FetchMany<object, object>(null!, null!));
    private static readonly MethodInfo _thenFetch = _definition(() => EagerFetchingExtensionMethods.ThenFetch<object, object, object>(null!, null!));
    private static readonly MethodInfo _querySource = _definition(() => _newQuerySource<object>(null!));

    /// <summary><c>source.Where(x => values.Contains(x))</c>, with <paramref name="values"/> sent as query parameters.</summary>
    public static Expression WhereIn(Expression source, System.Type elementType, IReadOnlyList<object> values)
    {
        var typedValues = Array.CreateInstance(elementType, values.Count);
        for (var i = 0; i < values.Count; i++) typedValues.SetValue(values[i], i);

        var x = Expression.Parameter(elementType, "x");
        var contains = Expression.Call(_enumerableContains.MakeGenericMethod(elementType), Expression.Constant(typedValues), x);
        return Where(source, Expression.Lambda(contains, x));
    }

    /// <summary>
    /// <c>source.Where(x => subquery.Any(y => y == x))</c>: the subquery stays in SQL. An EXISTS on entity equality,
    /// which NHibernate compares column by column, works for composite keys too; an IN on a column tuple is refused
    /// by SQL Server.
    /// </summary>
    public static Expression WhereInSubquery(Expression source, Expression subquery, System.Type elementType)
    {
        var x = Expression.Parameter(elementType, "x");
        var y = Expression.Parameter(elementType, "y");
        var sameEntity = Expression.Lambda(Expression.Equal(y, x), y);
        var any = Expression.Call(_any.MakeGenericMethod(elementType), subquery, Expression.Quote(sameEntity));
        return Where(source, Expression.Lambda(any, x));
    }

    public static Expression Where(Expression source, LambdaExpression predicate)
        => Expression.Call(_where.MakeGenericMethod(predicate.Parameters[0].Type), source, Expression.Quote(predicate));

    public static Expression Select(Expression source, LambdaExpression selector)
        => Expression.Call(_select.MakeGenericMethod(selector.Parameters[0].Type, selector.ReturnType), source, Expression.Quote(selector));

    public static Expression SelectMany(Expression source, LambdaExpression selector, System.Type elementType)
        => Expression.Call(_selectMany.MakeGenericMethod(selector.Parameters[0].Type, elementType), source, Expression.Quote(selector));

    public static Expression FetchMany(Expression source, FetchNode collection)
        => Expression.Call(_fetchMany.MakeGenericMethod(collection.OwnerType, collection.RelatedType), source, Expression.Quote(collection.Selector));

    /// <summary><c>fetchRequest.ThenFetch(reference.Selector)</c> on a fetch request whose last fetched type is <paramref name="fetched"/>.</summary>
    public static Expression ThenFetch(Expression fetchRequest, System.Type queried, System.Type fetched, FetchNode reference)
        => Expression.Call(_thenFetch.MakeGenericMethod(queried, fetched, reference.RelatedType), fetchRequest, Expression.Quote(reference.Selector));

    /// <summary>
    /// A query source for <paramref name="elementType"/> on the session of <paramref name="provider"/>: the same
    /// <c>NhQueryable</c> that <c>ISession.Query&lt;T&gt;()</c> creates.
    /// </summary>
    public static ConstantExpression QuerySource(System.Type elementType, DefaultQueryProvider provider)
        => Expression.Constant(_querySource.MakeGenericMethod(elementType).Invoke(null, new object[] { provider })!);

    /// <summary>Registers <paramref name="query"/> in the session's batch of futures.</summary>
    public static IFutureLoad ToFuture(IQueryable query)
        => (IFutureLoad)Activator.CreateInstance(typeof(FutureLoad<>).MakeGenericType(query.ElementType), query)!;

    // DefaultQueryProvider.Session is the one contact with NHibernate beyond public LINQ: the session is only handed
    // to NhQueryable's public constructor, the way ISession.Query<T>() does.
    private static IQueryable<T> _newQuerySource<T>(DefaultQueryProvider provider) => new NhQueryable<T>(provider.Session);

    // A call returning a value type is wrapped in a boxing conversion; one returning a reference type is not.
    private static MethodInfo _definition(Expression<Func<object>> call)
        => ((MethodCallExpression)(call.Body is UnaryExpression boxing ? boxing.Operand : call.Body)).Method.GetGenericMethodDefinition();

    private sealed class FutureLoad<T> : IFutureLoad
    {
        private readonly IFutureEnumerable<T> _future;

        public FutureLoad(IQueryable query)
        {
            _future = ((IQueryable<T>)query).ToFuture();
        }

        // The results are not needed: reading them is what loads the entities and collections into the session.
        public void Load() => _future.GetEnumerable().ToList();

        public async Task LoadAsync(CancellationToken cancellationToken) => (await _future.GetEnumerableAsync(cancellationToken).ConfigureAwait(false)).ToList();
    }
}

/// <summary>A query registered in the session's batch of futures, read only for its effect on the session.</summary>
internal interface IFutureLoad
{
    void Load();

    Task LoadAsync(CancellationToken cancellationToken);
}
