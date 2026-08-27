namespace NHibernate.Extensions.AsSplitQuery;

using NHibernate;
using NHibernate.Impl;
using NHibernate.Persister.Collection;
using NHibernate.Persister.Entity;
using System;
using System.Linq;
using System.Reflection;

/// <summary>
/// Reads NHibernate's mapping metadata to find how a child entity points back at its parent.
/// A split query rebuilds an association from the child side, so it needs the property on the child
/// that carries the collection's foreign key.
/// </summary>
internal class EntityMapper
{
    private readonly ISession _session;

    public EntityMapper(ISession session)
    {
        _session = session;
    }

    /// <summary>
    /// Finds the back-reference property on the child entity, after checking that the collection is
    /// one a split query can reproduce faithfully.
    /// </summary>
    public PropertyInfo FindBackReferenceProperty(Type parentType, PropertyInfo collectionProperty, Type childType)
    {
        var sessionFactory = (SessionFactoryImpl)_session.SessionFactory;
        var collectionPersister = _getCollectionPersister(sessionFactory, parentType, collectionProperty);

        CollectionFetchValidator.EnsureSupported(collectionPersister, parentType.Name, collectionProperty.Name);

        var fkColumnName = _getSingleKeyColumnName(collectionPersister, parentType, collectionProperty);
        return _findPropertyByColumnName(sessionFactory, childType, fkColumnName, parentType, collectionProperty);
    }

    private AbstractCollectionPersister _getCollectionPersister(SessionFactoryImpl sessionFactory, Type parentType, PropertyInfo collectionProperty)
    {
        var roleName = $"{parentType.FullName}.{collectionProperty.Name}";
        var collectionPersister = sessionFactory.GetCollectionMetadata(roleName) as AbstractCollectionPersister;

        if (collectionPersister == null)
            throw new InvalidOperationException(
                $"Could not find collection metadata for '{parentType.Name}.{collectionProperty.Name}'. Is it mapped as a collection?");

        return collectionPersister;
    }

    private string _getSingleKeyColumnName(AbstractCollectionPersister collectionPersister, Type parentType, PropertyInfo collectionProperty)
    {
        if (collectionPersister.KeyColumnNames.Length > 1)
            throw new NotSupportedException(
                $"AsSplitQuery does not support composite foreign keys for collection '{parentType.Name}.{collectionProperty.Name}'. " +
                $"The collection uses {collectionPersister.KeyColumnNames.Length} key columns ({string.Join(", ", collectionPersister.KeyColumnNames)}). " +
                "Use a single-column foreign key instead.");

        return collectionPersister.KeyColumnNames[0];
    }

    /// <summary>
    /// A foreign key column is often mapped twice: once as the many-to-one reference and once as a
    /// plain scalar id. Only the reference can be navigated to reach the parent's identifier.
    /// </summary>
    private bool _isReferenceTo(PropertyInfo property, Type parentType)
    {
        return property.PropertyType.IsAssignableFrom(parentType) || parentType.IsAssignableFrom(property.PropertyType);
    }

    private PropertyInfo _findPropertyByColumnName(
        SessionFactoryImpl sessionFactory,
        Type entityType,
        string columnName,
        Type parentType,
        PropertyInfo collectionProperty)
    {
        var persister = (AbstractEntityPersister)sessionFactory.GetEntityPersister(entityType.FullName);

        foreach (var propertyName in persister.PropertyNames)
        {
            if (!persister.GetPropertyColumnNames(propertyName).Contains(columnName, StringComparer.OrdinalIgnoreCase))
                continue;

            var property = entityType.GetProperty(propertyName, BindingFlags.IgnoreCase | BindingFlags.Public | BindingFlags.Instance);
            if (property != null && _isReferenceTo(property, parentType))
                return property;
        }

        throw new NotSupportedException(
            $"AsSplitQuery cannot split the fetch of '{parentType.Name}.{collectionProperty.Name}': " +
            $"entity '{entityType.Name}' has no mapped reference back to '{parentType.Name}' on the foreign key column '{columnName}'. " +
            "A split query rebuilds the association from the child side, so the association must be bidirectional. " +
            "Map the inverse many-to-one on the child, or fetch this collection without AsSplitQuery().");
    }
}
