using System.Collections.Generic;

namespace NHibernate.Extensions.AsSplitQuery;

/// <summary>
/// Stores processed entities with composite (Type, ID) keys and a secondary index by type
/// for efficient type-based lookups without linear scans.
/// </summary>
internal class ProcessedEntityStore
{
    private readonly Dictionary<(System.Type, object), object> _entities = new();
    private readonly Dictionary<System.Type, List<object>> _entitiesByType = new();

    public void Add(System.Type entityType, object id, object entity)
    {
        var key = (entityType, id);
        if (_entities.ContainsKey(key))
            return;

        _entities[key] = entity;

        if (!_entitiesByType.TryGetValue(entityType, out var list))
        {
            list = new List<object>();
            _entitiesByType[entityType] = list;
        }
        list.Add(entity);
    }

    public void AddOrReplace(System.Type entityType, object id, object entity)
    {
        var key = (entityType, id);
        if (!_entities.ContainsKey(key))
        {
            if (!_entitiesByType.TryGetValue(entityType, out var list))
            {
                list = new List<object>();
                _entitiesByType[entityType] = list;
            }
            list.Add(entity);
        }
        _entities[key] = entity;
    }

    public List<object> GetByType(System.Type entityType)
    {
        return _entitiesByType.TryGetValue(entityType, out var list)
            ? list
            : new List<object>();
    }
}
