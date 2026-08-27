using NHibernate.Collection;
using NHibernate.Engine;
using NHibernate.Persister.Collection;
using System;
using System.Collections.Generic;
using System.Reflection;
using NHibernate.Extensions.AsSplitQuery.Models;

namespace NHibernate.Extensions.AsSplitQuery;

/// <summary>
/// Populates the mapped collections of the parent entities with the children loaded by the split
/// query, and registers them with the session exactly as NHibernate's own collection loader would.
/// </summary>
/// <remarks>
/// This is the one class that reaches into NHibernate internals: it writes the backing field of the
/// persistent collection wrapper and drives the persistence-context bookkeeping by hand. The
/// bookkeeping has three steps and all three are load-bearing:
/// <list type="number">
/// <item>the backing field must hold the right concrete collection type for the wrapper;</item>
/// <item><c>AfterInitialize</c> flips the wrapper to initialized and drains queued operations;</item>
/// <item><c>CollectionEntry.PostInitialize</c> stores the snapshot NHibernate diffs against at
/// flush time. Skipping it leaves the entry half-loaded and flushing then fails with
/// <c>AssertionFailure: no collection snapshot for orphan delete</c>.</item>
/// </list>
/// </remarks>
internal class CollectionInitializer
{
    public void HydrateCollections(
        FetchPath path,
        List<object> parentEntities,
        List<object> childEntities,
        ISessionImplementor sessionImpl)
    {
        var collectionPersister = sessionImpl.Factory.GetCollectionPersister(path.RoleName);
        var parentIdProperty = ReflectionCache.GetIdProperty(path.ParentEntityType, sessionImpl);
        var childrenByParentId = _groupChildrenByParentId(path, childEntities, parentIdProperty);

        foreach (var parent in parentEntities)
        {
            _hydrateParentCollection(parent, path, parentIdProperty, childrenByParentId, collectionPersister, sessionImpl);
        }
    }

    private Dictionary<object, List<object>> _groupChildrenByParentId(
        FetchPath path,
        List<object> childEntities,
        PropertyInfo parentIdProperty)
    {
        var grouped = new Dictionary<object, List<object>>();

        foreach (var child in childEntities)
        {
            var parentId = _readParentId(child, path, parentIdProperty);
            if (parentId == null)
                continue;

            if (!grouped.TryGetValue(parentId, out var siblings))
            {
                siblings = new List<object>();
                grouped[parentId] = siblings;
            }
            siblings.Add(child);
        }

        return grouped;
    }

    private object? _readParentId(object child, FetchPath path, PropertyInfo parentIdProperty)
    {
        var backRef = path.BackReferenceProperty!.GetValue(child);
        return backRef == null ? null : parentIdProperty.GetValue(backRef);
    }

    private void _hydrateParentCollection(
        object parent,
        FetchPath path,
        PropertyInfo parentIdProperty,
        Dictionary<object, List<object>> childrenByParentId,
        ICollectionPersister collectionPersister,
        ISessionImplementor sessionImpl)
    {
        var parentId = parentIdProperty.GetValue(parent);
        if (parentId == null)
            return;

        var persistentCollection = PersistentCollectionResolver.Resolve(parent, parentId, path, collectionPersister, sessionImpl);
        if (persistentCollection == null || persistentCollection.WasInitialized)
            return;

        childrenByParentId.TryGetValue(parentId, out var children);
        _initializeCollection(persistentCollection, path, children, collectionPersister, parentId, sessionImpl);
    }

    private void _initializeCollection(
        IPersistentCollection persistentCollection,
        FetchPath path,
        List<object>? children,
        ICollectionPersister collectionPersister,
        object parentId,
        ISessionImplementor sessionImpl)
    {
        var collectionTypeName = persistentCollection.GetType().Name;
        var backingCollection = _createAndPopulateBackingCollection(collectionTypeName, path, children);

        _setInternalCollectionField(persistentCollection, collectionTypeName, backingCollection);
        persistentCollection.AfterInitialize(collectionPersister);
        _registerAsLoaded(persistentCollection, collectionPersister, parentId, sessionImpl);
    }

    private object _createAndPopulateBackingCollection(string collectionTypeName, FetchPath path, List<object>? children)
    {
        var backingGenericType = _getBackingCollectionType(collectionTypeName);
        var concreteType = ReflectionCache.MakeGenericType(backingGenericType, path.ChildEntityType);
        var backingCollection = Activator.CreateInstance(concreteType)
            ?? throw new InvalidOperationException($"Failed to create backing collection of type {concreteType.FullName}.");

        if (children == null)
            return backingCollection;

        var addMethod = ReflectionCache.GetAddMethod(concreteType);
        foreach (var child in children)
        {
            addMethod.Invoke(backingCollection, new[] { child });
        }

        return backingCollection;
    }

    private static System.Type _getBackingCollectionType(string collectionTypeName)
    {
        if (collectionTypeName.Contains("Set"))
            return typeof(HashSet<>);
        if (collectionTypeName.Contains("Bag") || collectionTypeName.Contains("List"))
            return typeof(List<>);

        throw new NotSupportedException(_unsupportedCollectionMessage(collectionTypeName));
    }

    private static string _getInternalFieldName(string collectionTypeName)
    {
        if (collectionTypeName.Contains("Set"))
            return "WrappedSet";
        if (collectionTypeName.Contains("List"))
            return "WrappedList";
        if (collectionTypeName.Contains("Bag"))
            return "bag";

        throw new NotSupportedException(_unsupportedCollectionMessage(collectionTypeName));
    }

    private static string _unsupportedCollectionMessage(string collectionTypeName)
    {
        return $"AsSplitQuery does not support the collection type '{collectionTypeName}'. " +
               "Supported types: Set (ISet<T>), Bag (IList<T>), List (IList<T>). " +
               "Map, array and identifier-bag collections must be loaded without AsSplitQuery.";
    }

    private void _setInternalCollectionField(IPersistentCollection persistentCollection, string collectionTypeName, object backingCollection)
    {
        var fieldName = _getInternalFieldName(collectionTypeName);
        var field = ReflectionCache.GetInternalCollectionField(persistentCollection.GetType(), fieldName);
        field.SetValue(persistentCollection, backingCollection);
    }

    private void _registerAsLoaded(
        IPersistentCollection persistentCollection,
        ICollectionPersister collectionPersister,
        object parentId,
        ISessionImplementor sessionImpl)
    {
        var persistenceContext = sessionImpl.PersistenceContext;
        var collectionEntry = persistenceContext.GetCollectionEntry(persistentCollection);

        if (collectionEntry == null)
        {
            persistenceContext.AddInitializedCollection(collectionPersister, persistentCollection, parentId);
            collectionEntry = persistenceContext.GetCollectionEntry(persistentCollection);
        }

        collectionEntry?.PostInitialize(persistentCollection, persistenceContext);
    }
}
