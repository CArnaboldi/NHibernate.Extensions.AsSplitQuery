using NHibernate.Engine;
using NHibernate.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NHibernate.Extensions.AsSplitQuery.Models;

namespace NHibernate.Extensions.AsSplitQuery;

/// <summary>
/// Processes fetch levels by executing child queries and hydrating collections for each fetch path.
/// </summary>
internal class FetchLevelProcessor
{
    private readonly INhQueryProvider _underlyingProvider;
    private readonly FetchPathOrganizer _fetchPathOrganizer;
    private readonly ChildQueryBuilder _childQueryBuilder;
    private readonly CollectionHydrator _collectionHydrator;

    public FetchLevelProcessor(
        INhQueryProvider underlyingProvider,
        FetchPathOrganizer fetchPathOrganizer,
        ChildQueryBuilder childQueryBuilder,
        CollectionHydrator collectionHydrator)
    {
        _underlyingProvider = underlyingProvider;
        _fetchPathOrganizer = fetchPathOrganizer;
        _childQueryBuilder = childQueryBuilder;
        _collectionHydrator = collectionHydrator;
    }

    public void ProcessAllFetchLevels(
        List<List<FetchPath>> fetchLevels,
        List<object> rootResults,
        ProcessedEntityStore processedEntities,
        ISessionImplementor sessionImpl)
    {
        foreach (var level in fetchLevels)
        {
            foreach (var path in level)
            {
                _executeAndHydrateFetchPath(path, rootResults, processedEntities, sessionImpl);
            }
        }
    }

    private void _executeAndHydrateFetchPath(
        FetchPath path,
        List<object> rootResults,
        ProcessedEntityStore allEntities,
        ISessionImplementor sessionImpl)
    {
        var parentEntities = _fetchPathOrganizer.FindParentEntities(path, rootResults, allEntities);

        if (!parentEntities.Any() || _areCollectionsAlreadyInitialized(path, parentEntities, sessionImpl))
            return;

        var childQuery = _childQueryBuilder.BuildQuery(path, parentEntities, sessionImpl);
        var childResults = _executeChildQuery(childQuery);

        if (!childResults.Any())
            return;

        _addChildEntitiesToProcessed(childResults, allEntities, sessionImpl);
        _collectionHydrator.Hydrate(path, parentEntities, childResults, sessionImpl);
    }

    private bool _areCollectionsAlreadyInitialized(
        FetchPath path,
        List<object> parentEntities,
        ISessionImplementor sessionImpl)
    {
        var firstParent = parentEntities.FirstOrDefault();
        if (firstParent == null) return true;

        var roleName = $"{path.ParentEntityType.FullName}.{path.CollectionProperty.Name}";
        var collectionPersister = sessionImpl.Factory.GetCollectionPersister(roleName);
        var parentIdProperty = ReflectionCache.GetIdProperty(path.ParentEntityType, sessionImpl);
        var parentId = parentIdProperty.GetValue(firstParent);

        var collectionKey = new NHibernate.Engine.CollectionKey(collectionPersister, parentId);
        var persistentCollection = sessionImpl.PersistenceContext.GetCollection(collectionKey) as NHibernate.Collection.IPersistentCollection;

        if (persistentCollection == null)
        {
            var tempCollection = path.CollectionProperty.GetValue(firstParent);
            persistentCollection = tempCollection as NHibernate.Collection.IPersistentCollection;
        }

        return persistentCollection?.WasInitialized ?? false;
    }

    private List<object> _executeChildQuery(IQueryable childQuery)
    {
        var result = _underlyingProvider.Execute(childQuery.Expression);
        if (result == null)
            return new List<object>();
        return ((IEnumerable)result).Cast<object>().ToList();
    }

    private void _addChildEntitiesToProcessed(
        List<object> childResults,
        ProcessedEntityStore allEntities,
        ISessionImplementor sessionImpl)
    {
        foreach (var child in childResults)
        {
            var childType = child.GetType();
            var persister = sessionImpl.GetEntityPersister(childType.FullName, child);
            var id = persister.GetIdentifier(child);
            allEntities.Add(childType, id, child);
        }
    }
}
