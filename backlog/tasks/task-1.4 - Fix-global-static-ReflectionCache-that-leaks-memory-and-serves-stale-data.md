---
id: TASK-1.4
title: Fix global static ReflectionCache that leaks memory and serves stale data
status: Done
assignee: []
created_date: '2026-03-22 01:44'
updated_date: '2026-03-22 02:00'
labels:
  - correctness
  - architecture
  - memory-leak
milestone: m-0
dependencies: []
references:
  - src/NHibernate.Extensions.AsSplitQuery/ReflectionCache.cs
  - src/NHibernate.Extensions.AsSplitQuery/SplitQueryExecutor.cs
  - src/NHibernate.Extensions.AsSplitQuery/CollectionHydrator.cs
  - src/NHibernate.Extensions.AsSplitQuery/ChildQueryBuilder.cs
parent_task_id: TASK-1
priority: high
---

## Description

<!-- SECTION:DESCRIPTION:BEGIN -->
**Issue #4 — Global Static Cache with Stale Data Risk**

`ReflectionCache` is a fully static class with `ConcurrentDictionary` fields that live for the entire AppDomain lifetime. This creates two problems:

1. **Memory leak**: Cached entries are never evicted. In long-running applications, reflection data accumulates indefinitely.
2. **Stale data in multi-factory scenarios**: `GetIdProperty` caches by `Type` alone, but takes an `ISessionImplementor` parameter. If two different `SessionFactory` instances map the same entity type with different ID properties (e.g., multi-tenant applications), the second factory will get wrong cached data from the first.

**Current design:**
```csharp
internal static class ReflectionCache
{
    private static readonly ConcurrentDictionary<Type, PropertyInfo> _idPropertyCache = new();
    // ... all static
    
    public static PropertyInfo GetIdProperty(Type entityType, ISessionImplementor session)
    {
        return _idPropertyCache.GetOrAdd(entityType, type => _extractIdProperty(type, session));
    }
}
```

**What needs to happen:**
1. Make `ReflectionCache` an instance class, scoped to a `SessionFactory` (or at minimum, keyed by factory)
2. The cache should be created when `SplitQueryExecutor` is created and associated with the session's factory
3. Alternative: keep static but change the cache key for `_idPropertyCache` to `(ISessionFactory, Type)` to avoid cross-factory collisions
4. Consider adding cache eviction or making the cache lifetime tied to the `SessionFactory` lifetime
5. `ClearAll()` can remain for testing but should not be the primary cache management strategy
<!-- SECTION:DESCRIPTION:END -->

## Acceptance Criteria
<!-- AC:BEGIN -->
- [ ] #1 ReflectionCache for session-factory-dependent data (at minimum _idPropertyCache) is keyed by session factory identity, not just Type
- [ ] #2 Two different SessionFactory instances mapping the same entity type with different ID properties get correct, independent cache entries
- [ ] #3 Cache lifetime is bounded — either scoped to SessionFactory or has eviction strategy
- [ ] #4 All callers of ReflectionCache are updated to the new API
- [ ] #5 Test exists verifying that two different session factories do not get cross-contaminated cache entries
- [ ] #6 All existing tests continue to pass
<!-- AC:END -->

## Implementation Notes

<!-- SECTION:NOTES:BEGIN -->
Bug fix — first-shot attempt. Key _idPropertyCache by (ISessionFactory, Type) to prevent cross-factory stale data. Other caches are type-only and safe to remain global.
<!-- SECTION:NOTES:END -->
