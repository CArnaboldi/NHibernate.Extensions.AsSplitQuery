using NHibernate.Engine;
using System.Collections.Generic;
using NHibernate.Extensions.AsSplitQuery.Models;

namespace NHibernate.Extensions.AsSplitQuery;

/// <summary>
/// Handles the hydration of single (non-collection) reference properties on parent entities.
/// </summary>
internal class SingleReferenceHydrator
{
    public void Hydrate(
        FetchPath path,
        List<object> parentEntities,
        List<object> childEntities,
        ISessionImplementor sessionImpl)
    {
        var childByParentId = _mapChildrenToParentIds(path, childEntities, sessionImpl);
        _assignChildrenToParents(path, parentEntities, childByParentId, sessionImpl);
    }

    private Dictionary<object, object> _mapChildrenToParentIds(
        FetchPath path,
        List<object> childEntities,
        ISessionImplementor sessionImpl)
    {
        var parentIdProperty = ReflectionCache.GetIdProperty(path.ParentEntityType, sessionImpl);
        var childByParentId = new Dictionary<object, object>();

        foreach (var child in childEntities)
        {
            var backRef = path.BackReferenceProperty.GetValue(child);
            if (backRef != null)
            {
                var parentId = parentIdProperty.GetValue(backRef);
                if (parentId != null)
                    childByParentId[parentId] = child;
            }
        }

        return childByParentId;
    }

    private void _assignChildrenToParents(
        FetchPath path,
        List<object> parentEntities,
        Dictionary<object, object> childByParentId,
        ISessionImplementor sessionImpl)
    {
        var parentIdProperty = ReflectionCache.GetIdProperty(path.ParentEntityType, sessionImpl);

        foreach (var parent in parentEntities)
        {
            var parentId = parentIdProperty.GetValue(parent);
            if (parentId != null && childByParentId.TryGetValue(parentId, out var child))
            {
                path.CollectionProperty.SetValue(parent, child);
            }
        }
    }
}
