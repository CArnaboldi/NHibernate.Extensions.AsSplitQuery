namespace NHibernate.Extensions.AsSplitQuery;

using NHibernate;
using NHibernate.Engine;
using NHibernate.Linq;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using NHibernate.Extensions.AsSplitQuery.Models;

/// <summary>
/// Executes split queries by coordinating fetch path analysis, child query execution, and collection hydration.
/// </summary>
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

        var childQueryBuilder = new ChildQueryBuilder(session);
        var collectionHydrator = new CollectionHydrator();
        _fetchLevelProcessor = new FetchLevelProcessor(underlyingProvider, _fetchPathOrganizer, childQueryBuilder, collectionHydrator);
    }

    /// <summary>
    /// Executes a query using the split query strategy.
    /// </summary>
    public object? Execute(Expression expression)
    {
        var allFetchPaths = _fetchPathAnalyzer.ExtractFetchPaths(expression);

        if (!allFetchPaths.Any())
            return _underlyingProvider.Execute(expression);

        var rootExpression = _expressionRewriter.StripFetchOperations(expression);
        var rootResult = _underlyingProvider.Execute(rootExpression);

        if (rootResult != null && _isCollectionExpression(rootExpression))
        {
            return _executeSplitQueryForCollection(rootResult, expression, allFetchPaths);
        }
        else if (rootResult != null)
        {
            // Handle single entity results (First, Single, etc.)
            return _executeSplitQueryForSingleEntity(rootResult, allFetchPaths);
        }

        return rootResult;
    }

    private bool _isCollectionExpression(Expression expression)
    {
        var returnType = expression.Type;

        if (returnType == typeof(string))
            return false;

        return returnType.GetInterfaces()
            .Concat(new[] { returnType })
            .Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEnumerable<>));
    }

    private object _executeSplitQueryForCollection(object rootResult, Expression originalExpression, List<FetchPath> fetchPaths)
    {
        var rootResults = _convertToObjectList(rootResult);

        if (!rootResults.Any())
            return _createEmptyTypedEnumerable(originalExpression);

        var sessionImpl = (ISessionImplementor)_session;
        var processedEntities = _initializeProcessedEntities(rootResults, sessionImpl);
        var fetchLevels = _fetchPathOrganizer.OrganizeByLevel(fetchPaths);

        _fetchLevelProcessor.ProcessAllFetchLevels(fetchLevels, rootResults, processedEntities, sessionImpl);

        return _createTypedEnumerable(rootResults, rootResults[0].GetType());
    }

    private object _executeSplitQueryForSingleEntity(object entity, List<FetchPath> fetchPaths)
    {
        var sessionImpl = (ISessionImplementor)_session;
        var rootResults = new List<object> { entity };

        var processedEntities = _initializeProcessedEntities(rootResults, sessionImpl);
        var fetchLevels = _fetchPathOrganizer.OrganizeByLevel(fetchPaths);

        _fetchLevelProcessor.ProcessAllFetchLevels(fetchLevels, rootResults, processedEntities, sessionImpl);

        return entity;
    }

    private List<object> _convertToObjectList(object enumerable)
    {
        return ((IEnumerable)enumerable).Cast<object>().ToList();
    }

    private object _createEmptyTypedEnumerable(Expression expression)
    {
        return _createTypedEnumerable(new List<object>(), _getElementType(expression));
    }

    private ProcessedEntityStore _initializeProcessedEntities(List<object> entities, ISessionImplementor sessionImpl)
    {
        var store = new ProcessedEntityStore();

        foreach (var entity in entities)
        {
            var entityType = entity.GetType();
            var persister = sessionImpl.GetEntityPersister(entityType.FullName, entity);
            var id = persister.GetIdentifier(entity);
            store.AddOrReplace(entityType, id, entity);
        }

        return store;
    }

    private Type _getElementType(Expression expression)
    {
        var type = expression.Type;
        return type.IsGenericType && type.GetGenericArguments().Length > 0
            ? type.GetGenericArguments()[0]
            : typeof(object);
    }

    private object _createTypedEnumerable(List<object> results, Type elementType)
    {
        var listType = ReflectionCache.MakeGenericType(typeof(List<>), elementType);
        var typedList = (IList?)Activator.CreateInstance(listType);

        if (typedList == null)
            throw new InvalidOperationException($"Failed to create list of type {listType.FullName}");

        foreach (var item in results)
        {
            if (item != null)
                typedList.Add(item);
        }

        return typedList;
    }
}
