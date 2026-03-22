using NHibernate.Collection;
using NHibernate.Engine;
using NHibernate.Persister.Collection;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NHibernate.Extensions.AsSplitQuery.Models;

namespace NHibernate.Extensions.AsSplitQuery;

/// <summary>
/// Handles the hydration (population) of entity collections with loaded child entities.
/// Ensures collections are properly initialized in NHibernate's persistence context.
/// </summary>
internal class CollectionInitializer
{
    public void HydrateCollections(
        FetchPath path,
        List<object> parentEntities,
        List<object> childEntities,
        ISessionImplementor sessionImpl)
    {
        var childrenByParent = _groupChildrenByParent(path, childEntities, sessionImpl);
        var roleName = $"{path.ParentEntityType.FullName}.{path.CollectionProperty.Name}";
        var collectionPersister = sessionImpl.Factory.GetCollectionPersister(roleName);

        foreach (var parent in parentEntities)
        {
            _hydrateParentCollection(parent, path, childrenByParent, collectionPersister, sessionImpl);
        }
    }

    private Dictionary<object, List<object>> _groupChildrenByParent(
        FetchPath path,
        List<object> childEntities,
        ISessionImplementor sessionImpl)
    {
        var grouped = new Dictionary<object, List<object>>();
        var parentIdProperty = ReflectionCache.GetIdProperty(path.ParentEntityType, sessionImpl);

        foreach (var child in childEntities)
        {
            var backRef = path.BackReferenceProperty.GetValue(child);
            if (backRef == null) continue;

            var parentId = parentIdProperty.GetValue(backRef);
            if (parentId == null) continue;

            if (!grouped.ContainsKey(parentId))
                grouped[parentId] = new List<object>();

            grouped[parentId].Add(child);
        }

        return grouped;
    }

    private void _hydrateParentCollection(
        object parent,
        FetchPath path,
        Dictionary<object, List<object>> childrenByParent,
        ICollectionPersister collectionPersister,
        ISessionImplementor sessionImpl)
    {
        var parentIdProperty = ReflectionCache.GetIdProperty(path.ParentEntityType, sessionImpl);
        var parentId = parentIdProperty.GetValue(parent);

        if (parentId == null) return;

        var collectionKey = new CollectionKey(collectionPersister, parentId);
        var persistentCollection = _getPersistentCollection(collectionKey, parent, path, sessionImpl);

        if (persistentCollection == null) return;

        if (!persistentCollection.WasInitialized)
        {
            _initializeCollection(persistentCollection, path, parentId, childrenByParent, collectionPersister, sessionImpl);
        }
        else
        {
            _updateExistingCollection(persistentCollection, parentId, childrenByParent);
        }
    }

    private IPersistentCollection? _getPersistentCollection(
        CollectionKey collectionKey,
        object parent,
        FetchPath path,
        ISessionImplementor sessionImpl)
    {
        var persistentCollection = sessionImpl.PersistenceContext.GetCollection(collectionKey) as IPersistentCollection;

        if (persistentCollection == null)
        {
            var tempCollection = path.CollectionProperty.GetValue(parent);
            if (tempCollection != null)
                persistentCollection = tempCollection as IPersistentCollection;
        }

        return persistentCollection;
    }

    private void _initializeCollection(
        IPersistentCollection persistentCollection,
        FetchPath path,
        object parentId,
        Dictionary<object, List<object>> childrenByParent,
        ICollectionPersister collectionPersister,
        ISessionImplementor sessionImpl)
    {
        var collectionTypeName = persistentCollection.GetType().Name;
        var backingCollection = _createAndPopulateBackingCollection(collectionTypeName, path, parentId, childrenByParent);
        _setInternalCollectionField(persistentCollection, collectionTypeName, backingCollection);
        _registerCollectionAsInitialized(persistentCollection, collectionPersister, parentId, sessionImpl);
        _callAfterInitialize(persistentCollection, collectionPersister);
    }

    private object _createAndPopulateBackingCollection(
        string collectionTypeName,
        FetchPath path,
        object parentId,
        Dictionary<object, List<object>> childrenByParent)
    {
        var backingGenericType = _getBackingCollectionType(collectionTypeName);
        var concreteType = ReflectionCache.MakeGenericType(backingGenericType, path.ChildEntityType);
        var backingCollection = Activator.CreateInstance(concreteType)
            ?? throw new InvalidOperationException($"Failed to create backing collection of type {concreteType.FullName}");

        if (childrenByParent.TryGetValue(parentId, out var children))
        {
            var addMethod = ReflectionCache.GetAddMethod(concreteType);
            foreach (var child in children)
            {
                addMethod.Invoke(backingCollection, new[] { child });
            }
        }

        return backingCollection;
    }

    private static System.Type _getBackingCollectionType(string collectionTypeName)
    {
        if (collectionTypeName.Contains("Set"))
            return typeof(HashSet<>);
        if (collectionTypeName.Contains("Bag") || collectionTypeName.Contains("List"))
            return typeof(List<>);

        throw new NotSupportedException(
            $"AsSplitQuery does not support the collection type '{collectionTypeName}'. " +
            "Supported types: Set (ISet<T>), Bag (IList<T>), List (IList<T>).");
    }

    private static string _getInternalFieldName(string collectionTypeName)
    {
        if (collectionTypeName.Contains("Set"))
            return "WrappedSet";
        if (collectionTypeName.Contains("List"))
            return "WrappedList";
        if (collectionTypeName.Contains("Bag"))
            return "bag";

        throw new NotSupportedException(
            $"AsSplitQuery does not support the collection type '{collectionTypeName}'. " +
            "Supported types: Set (ISet<T>), Bag (IList<T>), List (IList<T>).");
    }

    private void _setInternalCollectionField(IPersistentCollection persistentCollection, string collectionTypeName, object backingCollection)
    {
        var fieldName = _getInternalFieldName(collectionTypeName);
        var collectionType = persistentCollection.GetType();
        var field = ReflectionCache.GetInternalCollectionField(collectionType, fieldName);
        field.SetValue(persistentCollection, backingCollection);
    }

    private void _registerCollectionAsInitialized(
        IPersistentCollection persistentCollection,
        ICollectionPersister collectionPersister,
        object parentId,
        ISessionImplementor sessionImpl)
    {
        var collectionEntry = sessionImpl.PersistenceContext.GetCollectionEntry(persistentCollection);

        if (collectionEntry == null)
        {
            sessionImpl.PersistenceContext.AddInitializedCollection(collectionPersister, persistentCollection, parentId);
        }
    }

    private void _callAfterInitialize(IPersistentCollection persistentCollection, ICollectionPersister collectionPersister)
    {
        persistentCollection.AfterInitialize(collectionPersister);
    }

    private void _updateExistingCollection(
        IPersistentCollection persistentCollection,
        object parentId,
        Dictionary<object, List<object>> childrenByParent)
    {
        var collection = persistentCollection as ICollection;
        if (collection == null) return;

        var clearMethod = ReflectionCache.GetClearMethod(collection.GetType());
        clearMethod?.Invoke(collection, null);

        if (childrenByParent.TryGetValue(parentId, out var children))
        {
            var addMethod = ReflectionCache.GetAddMethod(collection.GetType());
            foreach (var child in children)
            {
                addMethod.Invoke(collection, new[] { child });
            }
        }
    }
}
