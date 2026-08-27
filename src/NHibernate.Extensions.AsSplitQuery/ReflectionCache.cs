namespace NHibernate.Extensions.AsSplitQuery;

using NHibernate;
using NHibernate.Engine;
using NHibernate.Persister.Entity;
using System;
using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Reflection;

/// <summary>
/// Thread-safe cache for reflection operations to improve performance.
/// Caches frequently used reflection operations like property lookups and method invocations.
/// </summary>
internal static class ReflectionCache
{
    // A weak table rather than a plain dictionary keyed by the factory: the cache is static and a
    // strong key would keep every disposed SessionFactory, and its whole metamodel, alive forever.
    private static readonly ConditionalWeakTable<ISessionFactory, ConcurrentDictionary<Type, PropertyInfo>> _idPropertyCache = new();
    private static readonly ConcurrentDictionary<(Type, string), FieldInfo> _internalCollectionFieldCache = new();
    private static readonly ConcurrentDictionary<Type, MethodInfo> _addMethodCache = new();
    private static readonly ConcurrentDictionary<(Type, Type), MethodInfo> _queryMethodCache = new();
    private static readonly ConcurrentDictionary<(Type, Type), Type> _genericTypeCache = new();
    private static readonly ConcurrentDictionary<(MethodInfo, Type), MethodInfo> _genericMethodCache = new();

    /// <summary>
    /// Gets the ID property for an entity type, using cache when available.
    /// </summary>
    public static PropertyInfo GetIdProperty(Type entityType, ISessionImplementor session)
    {
        var perFactoryCache = _idPropertyCache.GetOrCreateValue(session.Factory);
        return perFactoryCache.GetOrAdd(entityType, type => _extractIdProperty(type, session));
    }

    /// <summary>
    /// Gets an internal collection field from a PersistentCollection type, using cache when available.
    /// </summary>
    public static FieldInfo GetInternalCollectionField(Type collectionType, string fieldName)
    {
        return _internalCollectionFieldCache.GetOrAdd((collectionType, fieldName), key =>
        {
            var (type, name) = key;
            return type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
                ?? throw new InvalidOperationException(
                    $"Could not find field '{name}' on type '{type.Name}'. " +
                    "This collection type may not be supported by AsSplitQuery.");
        });
    }

    /// <summary>
    /// Gets the Add method for a collection type, using cache when available.
    /// </summary>
    public static MethodInfo GetAddMethod(Type collectionType)
    {
        return _addMethodCache.GetOrAdd(collectionType, _extractAddMethod);
    }

    /// <summary>
    /// Gets the generic Query method from ISession, using cache when available.
    /// </summary>
    public static MethodInfo GetQueryMethod(Type entityType)
    {
        return _queryMethodCache.GetOrAdd((typeof(ISession), entityType), _extractQueryMethod);
    }

    /// <summary>
    /// Creates a generic type (e.g., HashSet&lt;T&gt;) using cache when available.
    /// </summary>
    public static Type MakeGenericType(Type genericTypeDefinition, Type typeArgument)
    {
        return _genericTypeCache.GetOrAdd((genericTypeDefinition, typeArgument), _createGenericType);
    }

    /// <summary>
    /// Gets a generic method specialization, using cache when available.
    /// </summary>
    public static MethodInfo MakeGenericMethod(MethodInfo genericMethod, Type typeArgument)
    {
        return _genericMethodCache.GetOrAdd((genericMethod, typeArgument),
            key => key.Item1.MakeGenericMethod(key.Item2));
    }

    private static PropertyInfo _extractIdProperty(Type entityType, ISessionImplementor session)
    {
        var persister = (AbstractEntityPersister)session.Factory.GetEntityPersister(entityType.FullName);
        var idPropertyName = persister.IdentifierPropertyName;
        return entityType.GetProperty(idPropertyName, BindingFlags.Public | BindingFlags.Instance)
            ?? throw new InvalidOperationException($"Could not find ID property '{idPropertyName}' on type '{entityType.Name}'");
    }

    private static MethodInfo _extractAddMethod(Type collectionType)
    {
        return collectionType.GetMethod("Add")
            ?? throw new InvalidOperationException($"Could not find Add method on type '{collectionType.Name}'");
    }

    private static MethodInfo _extractQueryMethod((Type sessionType, Type entityType) key)
    {
        var (sessionType, entityType) = key;
        var queryMethod = sessionType.GetMethod(nameof(ISession.Query), Type.EmptyTypes)
            ?? throw new InvalidOperationException("Could not find Query method on ISession");
        return queryMethod.MakeGenericMethod(entityType);
    }

    private static Type _createGenericType((Type generic, Type typeArg) key)
    {
        var (generic, typeArg) = key;
        return generic.MakeGenericType(typeArg);
    }
}
