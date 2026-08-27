namespace NHibernate.Extensions.AsSplitQuery;

using NHibernate;
using NHibernate.Engine;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using NHibernate.Extensions.AsSplitQuery.Models;

/// <summary>
/// Builds the child entity queries for one fetch path, filtered by the parent identifiers.
/// The identifiers are split into batches so a large root result set never produces an
/// <c>IN</c> clause wider than the database accepts.
/// </summary>
internal class ChildQueryBuilder
{
    private readonly ISession _session;

    private static readonly MethodInfo GenericContainsMethod = typeof(Enumerable)
        .GetMethods()
        .First(m => m.Name == nameof(Enumerable.Contains)
            && m.GetParameters().Length == 2
            && m.GetParameters()[0].ParameterType.GetGenericTypeDefinition() == typeof(IEnumerable<>));

    private static readonly MethodInfo GenericWhereMethod = typeof(Queryable)
        .GetMethods()
        .First(m => m.Name == nameof(Queryable.Where)
            && m.GetParameters().Length == 2
            && m.GetParameters()[1].ParameterType.GetGenericArguments()[0].GetGenericTypeDefinition() == typeof(Func<,>));

    public ChildQueryBuilder(ISession session)
    {
        _session = session;
    }

    /// <summary>
    /// Creates one query per batch of parent identifiers. The queries are independent and their
    /// results concatenate to the full child set.
    /// </summary>
    public List<IQueryable> BuildQueries(FetchPath path, List<object> parentEntities, ISessionImplementor sessionImpl)
    {
        var parentIdProperty = ReflectionCache.GetIdProperty(path.ParentEntityType, sessionImpl);
        var parentIds = _extractParentIds(parentEntities, sessionImpl);

        return _batchIds(parentIds, parentIdProperty.PropertyType)
            .Select(batch => _buildQueryForBatch(path, parentIdProperty, batch))
            .ToList();
    }

    private IQueryable _buildQueryForBatch(FetchPath path, PropertyInfo parentIdProperty, IList parentIds)
    {
        var baseQuery = _createBaseQuery(path.ChildEntityType);
        var filterExpression = _buildContainsExpression(path, parentIdProperty, parentIds);
        return _applyWhereClause(baseQuery, path.ChildEntityType, filterExpression);
    }

    private IQueryable _createBaseQuery(Type childEntityType)
    {
        var queryMethod = ReflectionCache.GetQueryMethod(childEntityType);
        var result = queryMethod.Invoke(_session, null);
        if (result == null)
            throw new InvalidOperationException($"Failed to create query for type {childEntityType.FullName}.");
        return (IQueryable)result;
    }

    private List<object> _extractParentIds(List<object> parentEntities, ISessionImplementor sessionImpl)
    {
        var ids = new List<object>(parentEntities.Count);
        var seen = new HashSet<object>();

        foreach (var parent in parentEntities)
        {
            var persister = sessionImpl.GetEntityPersister(EntityTypeResolver.Resolve(parent).FullName, parent);
            var identifier = persister.GetIdentifier(parent);
            if (identifier != null && seen.Add(identifier))
                ids.Add(identifier);
        }

        return ids;
    }

    private IEnumerable<IList> _batchIds(List<object> parentIds, Type idType)
    {
        var batchSize = AsSplitQueryOptions.ParentIdBatchSize;
        var listType = ReflectionCache.MakeGenericType(typeof(List<>), idType);

        for (var offset = 0; offset < parentIds.Count; offset += batchSize)
        {
            var batch = (IList?)Activator.CreateInstance(listType)
                ?? throw new InvalidOperationException($"Failed to create list of type {listType.FullName}.");

            for (var i = offset; i < Math.Min(offset + batchSize, parentIds.Count); i++)
                batch.Add(parentIds[i]);

            yield return batch;
        }
    }

    private Expression _buildContainsExpression(FetchPath path, PropertyInfo parentIdProperty, IList parentIds)
    {
        var childParam = Expression.Parameter(path.ChildEntityType, "child");
        var backRefProperty = Expression.Property(childParam, path.BackReferenceProperty!);
        var parentIdAccess = Expression.Property(backRefProperty, parentIdProperty);

        var containsMethod = ReflectionCache.MakeGenericMethod(GenericContainsMethod, parentIdProperty.PropertyType);
        var ienumerableType = ReflectionCache.MakeGenericType(typeof(IEnumerable<>), parentIdProperty.PropertyType);

        return Expression.Lambda(
            Expression.Call(null, containsMethod, Expression.Constant(parentIds, ienumerableType), parentIdAccess),
            childParam);
    }

    private IQueryable _applyWhereClause(IQueryable query, Type entityType, Expression filterLambda)
    {
        var whereMethod = ReflectionCache.MakeGenericMethod(GenericWhereMethod, entityType);
        var whereCall = Expression.Call(null, whereMethod, query.Expression, filterLambda);
        return query.Provider.CreateQuery(whereCall);
    }
}
