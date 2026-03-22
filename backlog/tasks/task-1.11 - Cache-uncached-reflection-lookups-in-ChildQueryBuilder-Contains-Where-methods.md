---
id: TASK-1.11
title: >-
  Cache uncached reflection lookups in ChildQueryBuilder (Contains, Where
  methods)
status: Done
assignee: []
created_date: '2026-03-22 01:45'
updated_date: '2026-03-22 01:59'
labels:
  - performance
  - correctness
  - reflection
milestone: m-0
dependencies: []
references:
  - src/NHibernate.Extensions.AsSplitQuery/ChildQueryBuilder.cs
  - src/NHibernate.Extensions.AsSplitQuery/ReflectionCache.cs
parent_task_id: TASK-1
priority: medium
---

## Description

<!-- SECTION:DESCRIPTION:BEGIN -->
**Issue #11 — Uncached Reflection in Hot Path**

`ChildQueryBuilder` performs reflection method lookups on every child query execution without caching, despite `ReflectionCache` existing for exactly this purpose.

**`_buildContainsExpression` (line 92-95):**
```csharp
var containsMethod = typeof(Enumerable)
    .GetMethods()
    .First(m => m.Name == "Contains" && m.GetParameters().Length == 2)
    .MakeGenericMethod(parentIdProperty.PropertyType);
```

**`_applyWhereClause` (line 106-109):**
```csharp
var whereMethod = typeof(Queryable)
    .GetMethods()
    .First(m => m.Name == "Where" && m.GetParameters().Length == 2)
    .MakeGenericMethod(entityType);
```

Both scan all methods on `Enumerable`/`Queryable` every time a child query is built. Additionally, `.First()` with a name match is fragile — if Microsoft adds an overload in a future .NET version, the wrong method could be selected.

**What needs to happen:**
1. Cache the base `MethodInfo` for `Enumerable.Contains` and `Queryable.Where` (before generic specialization) as static fields, similar to how `GenericFetchMethod` is already cached at line 20-22
2. Cache the generic-specialized versions in `ReflectionCache` keyed by type argument
3. Use more specific method resolution than `.First(m => m.Name == ...)` — check parameter types, not just count, to be robust against future overloads
<!-- SECTION:DESCRIPTION:END -->

## Acceptance Criteria
<!-- AC:BEGIN -->
- [ ] #1 Enumerable.Contains base MethodInfo is resolved once and cached (not scanned per query)
- [ ] #2 Queryable.Where base MethodInfo is resolved once and cached (not scanned per query)
- [ ] #3 Generic-specialized versions (MakeGenericMethod) are cached in ReflectionCache keyed by type argument
- [ ] #4 Method resolution uses parameter type checks, not just name + parameter count, to select the correct overload
- [ ] #5 All existing tests pass
- [ ] #6 No new reflection scan (GetMethods + LINQ filter) occurs in the per-query execution path
<!-- AC:END -->

## Implementation Notes

<!-- SECTION:NOTES:BEGIN -->
trivial — skipping brainstorm/plan. Cache Contains and Where base MethodInfo as static fields, cache generic specializations in ReflectionCache.
<!-- SECTION:NOTES:END -->
