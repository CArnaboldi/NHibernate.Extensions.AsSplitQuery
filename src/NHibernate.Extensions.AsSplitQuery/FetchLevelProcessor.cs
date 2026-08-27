using NHibernate.Engine;
using NHibernate.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NHibernate.Extensions.AsSplitQuery.Models;

namespace NHibernate.Extensions.AsSplitQuery;

/// <summary>
/// Walks the fetch paths depth by depth, loading each level's children with its own query and
/// handing them to the collection initializer. Shallower levels run first so a nested fetch always
/// finds its parents already materialized.
/// </summary>
internal class FetchLevelProcessor
{
    private readonly INhQueryProvider _underlyingProvider;
    private readonly ChildQueryBuilder _childQueryBuilder;
    private readonly CollectionInitializer _collectionInitializer;

    public FetchLevelProcessor(
        INhQueryProvider underlyingProvider,
        ChildQueryBuilder childQueryBuilder,
        CollectionInitializer collectionInitializer)
    {
        _underlyingProvider = underlyingProvider;
        _childQueryBuilder = childQueryBuilder;
        _collectionInitializer = collectionInitializer;
    }

    public void ProcessAllFetchLevels(
        List<List<FetchPath>> fetchLevels,
        List<object> rootResults,
        ProcessedEntityStore processedEntities,
        ISessionImplementor sessionImpl)
    {
        foreach (var path in fetchLevels.SelectMany(level => level))
        {
            var work = _planFetchPath(path, rootResults, processedEntities, sessionImpl);
            if (work == null)
                continue;

            var childResults = new List<object>();
            foreach (var childQuery in work.ChildQueries)
            {
                _collectResults(_underlyingProvider.Execute(childQuery.Expression), childResults);
            }

            _applyChildren(work, childResults, processedEntities, sessionImpl);
        }
    }

    public async Task ProcessAllFetchLevelsAsync(
        List<List<FetchPath>> fetchLevels,
        List<object> rootResults,
        ProcessedEntityStore processedEntities,
        ISessionImplementor sessionImpl,
        CancellationToken cancellationToken)
    {
        foreach (var path in fetchLevels.SelectMany(level => level))
        {
            var work = _planFetchPath(path, rootResults, processedEntities, sessionImpl);
            if (work == null)
                continue;

            var childResults = new List<object>();
            foreach (var childQuery in work.ChildQueries)
            {
                var result = await _underlyingProvider
                    .ExecuteAsync<object>(childQuery.Expression, cancellationToken)
                    .ConfigureAwait(false);
                _collectResults(result, childResults);
            }

            _applyChildren(work, childResults, processedEntities, sessionImpl);
        }
    }

    /// <summary>
    /// Resolves the parents of one fetch path and builds its child queries, or returns null when
    /// the path needs no database work. Reference paths are settled here: the root query already
    /// loaded them, and registering their targets lets a nested collection fetch find its parents.
    /// </summary>
    private FetchWork? _planFetchPath(
        FetchPath path,
        List<object> rootResults,
        ProcessedEntityStore allEntities,
        ISessionImplementor sessionImpl)
    {
        var candidateParents = path.ParentPath == null ? rootResults : allEntities.GetByType(path.ParentEntityType);

        if (!path.IsCollection)
        {
            _registerReferenceTargets(path, candidateParents, allEntities, sessionImpl);
            return null;
        }

        var parents = _selectParentsNeedingHydration(path, candidateParents, sessionImpl);
        if (parents.Count == 0)
            return null;

        return new FetchWork(path, parents, _childQueryBuilder.BuildQueries(path, parents, sessionImpl));
    }

    private void _applyChildren(
        FetchWork work,
        List<object> childResults,
        ProcessedEntityStore allEntities,
        ISessionImplementor sessionImpl)
    {
        _registerEntities(childResults, allEntities, sessionImpl);
        _collectionInitializer.HydrateCollections(work.Path, work.Parents, childResults, sessionImpl);
    }

    private void _collectResults(object? queryResult, List<object> destination)
    {
        if (queryResult != null)
            destination.AddRange(((IEnumerable)queryResult).Cast<object>());
    }

    /// <summary>
    /// Keeps only the parents whose collection is still unloaded. Testing one representative parent
    /// would silently leave every other parent unhydrated whenever the session already held one of
    /// them, and re-populating an initialized collection would discard unflushed changes.
    /// </summary>
    private List<object> _selectParentsNeedingHydration(FetchPath path, List<object> candidateParents, ISessionImplementor sessionImpl)
    {
        var collectionPersister = sessionImpl.Factory.GetCollectionPersister(path.RoleName);
        var parentIdProperty = ReflectionCache.GetIdProperty(path.ParentEntityType, sessionImpl);

        return candidateParents
            .Where(parent =>
            {
                var parentId = parentIdProperty.GetValue(parent);
                return parentId != null
                    && PersistentCollectionResolver.NeedsHydration(parent, parentId, path, collectionPersister, sessionImpl);
            })
            .ToList();
    }

    private void _registerReferenceTargets(
        FetchPath path,
        List<object> parents,
        ProcessedEntityStore allEntities,
        ISessionImplementor sessionImpl)
    {
        var targets = parents
            .Select(parent => path.FetchedProperty.GetValue(parent))
            .Where(target => target != null)
            .Select(target => target!)
            .ToList();

        _registerEntities(targets, allEntities, sessionImpl);
    }

    private void _registerEntities(List<object> entities, ProcessedEntityStore allEntities, ISessionImplementor sessionImpl)
    {
        foreach (var entity in entities)
        {
            var entityType = EntityTypeResolver.Resolve(entity);
            var persister = sessionImpl.GetEntityPersister(entityType.FullName, entity);
            allEntities.Add(entityType, persister.GetIdentifier(entity), entity);
        }
    }

    private sealed record FetchWork(FetchPath Path, List<object> Parents, List<IQueryable> ChildQueries);
}
