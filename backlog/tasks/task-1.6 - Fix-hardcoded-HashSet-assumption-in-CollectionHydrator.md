---
id: TASK-1.6
title: Fix hardcoded HashSet assumption in CollectionHydrator
status: Done
assignee: []
created_date: '2026-03-22 01:44'
updated_date: '2026-03-22 02:14'
labels:
  - correctness
  - feature
  - collection-types
milestone: m-0
dependencies: []
references:
  - src/NHibernate.Extensions.AsSplitQuery/CollectionHydrator.cs
  - src/NHibernate.Extensions.AsSplitQuery/ReflectionCache.cs
  - README.md
parent_task_id: TASK-1
priority: medium
---

## Description

<!-- SECTION:DESCRIPTION:BEGIN -->
**Issue #6 — Hardcoded Collection Type**

`CollectionHydrator` always creates `HashSet<T>` as the backing collection and sets it via a private field called `WrappedSet` on the persistent collection. This only works for NHibernate `Set` mappings.

If a user maps their collection as:
- **Bag** (`IList<T>`) — no `WrappedSet` field exists; `_extractWrappedSetField` throws
- **List** (ordered `IList<T>`) — same problem
- **Map** (`IDictionary<K,V>`) — completely different structure

**Current code in `_createAndPopulateWrappedSet` (line 137-158):**
```csharp
var hashSetType = ReflectionCache.MakeGenericType(typeof(HashSet<>), path.ChildEntityType);
var newSet = Activator.CreateInstance(hashSetType);
```

**And `_setWrappedSetField` (line 160-165):**
```csharp
var wrappedSetField = ReflectionCache.GetWrappedSetField(collectionType);
wrappedSetField.SetValue(persistentCollection, wrappedSet);
```

**What needs to happen:**
1. Detect the actual collection type from NHibernate metadata (the `ICollectionPersister` knows if it's a Set, Bag, List, or Map)
2. Create the appropriate backing collection type based on the mapping
3. Use the correct internal field name for each collection type (e.g., `PersistentBag` uses a different internal field than `PersistentGenericSet`)
4. For unsupported collection types (e.g., Map), throw a clear `NotSupportedException` with a message explaining which types are supported
5. Update README to clearly document which collection mapping types are supported
<!-- SECTION:DESCRIPTION:END -->

## Acceptance Criteria
<!-- AC:BEGIN -->
- [ ] #1 CollectionHydrator detects the actual NHibernate collection type (Set, Bag, List) from persister metadata
- [ ] #2 Set-mapped collections continue to work as before using HashSet backing
- [ ] #3 Bag-mapped collections are supported with the correct backing type (List<T>)
- [ ] #4 List-mapped collections are supported with the correct backing type (List<T>) preserving order
- [ ] #5 Unsupported collection types (Map, custom) throw NotSupportedException with a clear message naming the unsupported type and listing supported alternatives
- [ ] #6 New integration tests exist for Bag and List collection mappings
- [ ] #7 README Limitations section clearly documents which collection types are supported
<!-- AC:END -->

## Implementation Notes

<!-- SECTION:NOTES:BEGIN -->
Bug fix — first-shot. Detect PersistentCollection type and use appropriate backing collection and internal field name. Support PersistentGenericSet (HashSet), PersistentGenericBag (List), PersistentGenericList (List).
<!-- SECTION:NOTES:END -->
