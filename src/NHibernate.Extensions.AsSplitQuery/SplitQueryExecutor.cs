namespace NHibernate.Extensions.AsSplitQuery;

using NHibernate;
using NHibernate.Engine;
using NHibernate.Linq;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using NHibernate.Extensions.AsSplitQuery.Models;

/// <summary>
/// Executes a query as a root query plus one query per fetched collection, then rebuilds the object
/// graph in memory. Coordinates fetch path analysis, child query execution and collection hydration.
/// </summary>
/// <remarks>
/// The synchronous and asynchronous entry points differ only in how the queries are issued; the
/// planning and the in-memory hydration are shared. The duplication mirrors NHibernate's own
/// sync/async pairs and is preferred to running one over the other.
/// </remarks>
internal class SplitQueryExecutor
{
    private readonly ISession _session;
    private readonly INhQueryProvider _underlyingProvider;
    private readonly FetchPathAnalyzer _fetchPathAnalyzer;
    private readonly FetchPathOrganizer _fetchPathOrganizer;
    private readonly ExpressionRewriter _expressionRewriter;
    private readonly FetchLevelProcessor _fetchLevelProcessor;

    public SplitQueryExecutor(ISession session, INhQueryProvider underlyingProvider)
    {
        _session = session;
        _underlyingProvider = underlyingProvider;
        _fetchPathAnalyzer = new FetchPathAnalyzer(session);
        _fetchPathOrganizer = new FetchPathOrganizer();
        _expressionRewriter = new ExpressionRewriter();
        _fetchLevelProcessor = new FetchLevelProcessor(underlyingProvider, new ChildQueryBuilder(session), new CollectionInitializer());
    }

    /// <summary>
    /// Executes a query using the split query strategy.
    /// </summary>
    public object? Execute(Expression expression)
    {
        var plan = _createPlan(expression);

        if (plan.RunsUnsplit)
            return _underlyingProvider.Execute(plan.RootExpression);

        var rootResult = _underlyingProvider.Execute(plan.RootExpression);
        if (rootResult == null)
            return null;

        var rootEntities = _toRootEntities(rootResult, plan);
        if (rootEntities.Count > 0)
        {
            var (store, levels, sessionImpl) = _prepareHydration(rootEntities, plan);
            _fetchLevelProcessor.ProcessAllFetchLevels(levels, rootEntities, store, sessionImpl);
        }

        return _shapeResult(rootResult, rootEntities, plan);
    }

    /// <summary>
    /// Executes a query using the split query strategy, issuing every database round trip
    /// asynchronously.
    /// </summary>
    public async Task<object?> ExecuteAsync(Expression expression, CancellationToken cancellationToken)
    {
        var plan = _createPlan(expression);

        if (plan.RunsUnsplit)
            return await _underlyingProvider.ExecuteAsync<object>(plan.RootExpression, cancellationToken).ConfigureAwait(false);

        var rootResult = await _underlyingProvider.ExecuteAsync<object>(plan.RootExpression, cancellationToken).ConfigureAwait(false);
        if (rootResult == null)
            return null;

        var rootEntities = _toRootEntities(rootResult, plan);
        if (rootEntities.Count > 0)
        {
            var (store, levels, sessionImpl) = _prepareHydration(rootEntities, plan);
            await _fetchLevelProcessor
                .ProcessAllFetchLevelsAsync(levels, rootEntities, store, sessionImpl, cancellationToken)
                .ConfigureAwait(false);
        }

        return _shapeResult(rootResult, rootEntities, plan);
    }

    private ExecutionPlan _createPlan(Expression expression)
    {
        var fetchPaths = _fetchPathAnalyzer.ExtractFetchPaths(expression);

        if (!fetchPaths.Any(path => path.IsCollection))
            return ExecutionPlan.Unsplit(expression);

        var rootExpression = _expressionRewriter.StripCollectionFetches(expression);
        var returnsSequence = _isSequence(rootExpression.Type);
        var elementType = _getResultElementType(rootExpression, returnsSequence);

        // A count, an aggregate or a projection returns values, not entities: there is no graph to
        // rebuild, and the collection fetches it carried could not have influenced the result.
        if (!_isMappedEntity(elementType))
            return ExecutionPlan.Unsplit(rootExpression);

        return new ExecutionPlan
        {
            RootExpression = rootExpression,
            RunsUnsplit = false,
            ReturnsSequence = returnsSequence,
            ElementType = elementType,
            FetchPaths = fetchPaths
        };
    }

    private List<object> _toRootEntities(object rootResult, ExecutionPlan plan)
    {
        return plan.ReturnsSequence
            ? ((IEnumerable)rootResult).Cast<object>().Where(entity => entity != null).ToList()
            : new List<object> { rootResult };
    }

    private (ProcessedEntityStore Store, List<List<FetchPath>> Levels, ISessionImplementor SessionImpl) _prepareHydration(
        List<object> rootEntities,
        ExecutionPlan plan)
    {
        var sessionImpl = (ISessionImplementor)_session;
        return (_registerRootEntities(rootEntities, sessionImpl), _fetchPathOrganizer.OrganizeByLevel(plan.FetchPaths), sessionImpl);
    }

    private object _shapeResult(object rootResult, List<object> rootEntities, ExecutionPlan plan)
    {
        return plan.ReturnsSequence ? _createTypedList(rootEntities, plan.ElementType) : rootResult;
    }

    private ProcessedEntityStore _registerRootEntities(List<object> entities, ISessionImplementor sessionImpl)
    {
        var store = new ProcessedEntityStore();

        foreach (var entity in entities)
        {
            var entityType = EntityTypeResolver.Resolve(entity);
            var persister = sessionImpl.GetEntityPersister(entityType.FullName, entity);
            store.Add(entityType, persister.GetIdentifier(entity), entity);
        }

        return store;
    }

    private bool _isSequence(System.Type returnType)
    {
        if (returnType == typeof(string))
            return false;

        return returnType.GetInterfaces()
            .Concat(new[] { returnType })
            .Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEnumerable<>));
    }

    private bool _isMappedEntity(System.Type type)
    {
        return type.FullName != null && _session.SessionFactory.GetClassMetadata(type) != null;
    }

    /// <summary>
    /// The type of a single result row: the element type for a sequence, the expression type itself
    /// for First/Single/Count and friends.
    /// </summary>
    private System.Type _getResultElementType(Expression expression, bool returnsSequence)
    {
        var type = expression.Type;

        if (!returnsSequence)
            return type;

        return type.IsGenericType && type.GetGenericArguments().Length > 0
            ? type.GetGenericArguments()[0]
            : typeof(object);
    }

    /// <summary>
    /// Builds the strongly typed list the caller's LINQ pipeline expects. The element type comes
    /// from the expression, not from the first row: a polymorphic query returns subclasses, and a
    /// list typed after the first row's concrete class would reject all the others.
    /// </summary>
    private object _createTypedList(List<object> results, System.Type elementType)
    {
        var listType = ReflectionCache.MakeGenericType(typeof(List<>), elementType);
        var typedList = (IList?)Activator.CreateInstance(listType)
            ?? throw new InvalidOperationException($"Failed to create list of type {listType.FullName}.");

        foreach (var item in results)
        {
            typedList.Add(item);
        }

        return typedList;
    }

    /// <summary>
    /// What the executor decided to do with one expression, computed once and shared by the
    /// synchronous and asynchronous paths.
    /// </summary>
    private sealed class ExecutionPlan
    {
        public required Expression RootExpression { get; init; }

        /// <summary>The query carries nothing worth splitting; hand it straight to NHibernate.</summary>
        public required bool RunsUnsplit { get; init; }

        public bool ReturnsSequence { get; init; }
        public System.Type ElementType { get; init; } = typeof(object);
        public List<FetchPath> FetchPaths { get; init; } = new();

        public static ExecutionPlan Unsplit(Expression expression)
            => new() { RootExpression = expression, RunsUnsplit = true };
    }
}
