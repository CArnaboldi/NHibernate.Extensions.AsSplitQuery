using NHibernate.Engine;
using System.Collections.Generic;
using NHibernate.Extensions.AsSplitQuery.Models;

namespace NHibernate.Extensions.AsSplitQuery;

/// <summary>
/// Thin routing facade that delegates hydration to specialized classes
/// based on whether the fetch path is a collection or a single reference.
/// </summary>
internal class CollectionHydrator
{
    private readonly CollectionInitializer _collectionInitializer = new();
    private readonly SingleReferenceHydrator _singleReferenceHydrator = new();

    public void Hydrate(
        FetchPath path,
        List<object> parentEntities,
        List<object> childEntities,
        ISessionImplementor sessionImpl)
    {
        if (!path.IsCollection)
        {
            _singleReferenceHydrator.Hydrate(path, parentEntities, childEntities, sessionImpl);
            return;
        }

        _collectionInitializer.HydrateCollections(path, parentEntities, childEntities, sessionImpl);
    }
}
