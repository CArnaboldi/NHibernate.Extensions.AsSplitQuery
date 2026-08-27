using System;
using System.Collections.Generic;
using System.Linq;

namespace NHibernate.Extensions.AsSplitQuery;

/// <summary>
/// Stores the entities materialized during one split-query execution, keyed by (type, id) so that
/// two entity types sharing an id value never collide, with a secondary index by type so a fetch
/// level can find its parents without scanning.
/// </summary>
internal class ProcessedEntityStore
{
    private readonly Dictionary<(System.Type, object), object> _entities = new();
    private readonly Dictionary<System.Type, List<object>> _entitiesByType = new();

    /// <summary>
    /// Registers an entity. An id already present keeps the instance registered first, which is the
    /// one NHibernate's identity map handed out.
    /// </summary>
    public void Add(System.Type entityType, object id, object entity)
    {
        var key = (entityType, id);
        if (_entities.ContainsKey(key))
            return;

        _entities[key] = entity;
        _indexByType(entityType).Add(entity);
    }

    /// <summary>
    /// Returns every stored entity assignable to <paramref name="entityType"/>, so a fetch declared
    /// on a base class still finds instances registered under their concrete subclass.
    /// </summary>
    public List<object> GetByType(System.Type entityType)
    {
        return _entitiesByType
            .Where(pair => entityType.IsAssignableFrom(pair.Key))
            .SelectMany(pair => pair.Value)
            .ToList();
    }

    private List<object> _indexByType(System.Type entityType)
    {
        if (_entitiesByType.TryGetValue(entityType, out var list))
            return list;

        list = new List<object>();
        _entitiesByType[entityType] = list;
        return list;
    }
}
