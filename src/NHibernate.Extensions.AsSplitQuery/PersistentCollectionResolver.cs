using NHibernate.Collection;
using NHibernate.Engine;
using NHibernate.Persister.Collection;
using NHibernate.Extensions.AsSplitQuery.Models;

namespace NHibernate.Extensions.AsSplitQuery;

/// <summary>
/// Locates the <see cref="IPersistentCollection"/> backing a parent entity's mapped collection.
/// Both the planning side (which parents still need loading) and the hydration side must look at
/// the very same instance, so the lookup lives in one place.
/// </summary>
internal static class PersistentCollectionResolver
{
    /// <summary>
    /// Returns the persistent collection for <paramref name="parent"/>, or null when the property
    /// holds a plain collection that NHibernate never wrapped.
    /// </summary>
    public static IPersistentCollection? Resolve(
        object parent,
        object parentId,
        FetchPath path,
        ICollectionPersister collectionPersister,
        ISessionImplementor sessionImpl)
    {
        var collectionKey = new CollectionKey(collectionPersister, parentId);
        var registered = sessionImpl.PersistenceContext.GetCollection(collectionKey);

        return registered ?? path.FetchedProperty.GetValue(parent) as IPersistentCollection;
    }

    /// <summary>
    /// True when the parent's collection still has to be loaded. An already initialized collection
    /// is left untouched: NHibernate's copy is authoritative and may carry unflushed changes.
    /// </summary>
    public static bool NeedsHydration(
        object parent,
        object parentId,
        FetchPath path,
        ICollectionPersister collectionPersister,
        ISessionImplementor sessionImpl)
    {
        var persistentCollection = Resolve(parent, parentId, path, collectionPersister, sessionImpl);
        return persistentCollection is { WasInitialized: false };
    }
}
