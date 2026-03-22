---
id: TASK-1.5
title: Fix cross-type entity ID collision in processedEntities dictionary
status: Done
assignee: []
created_date: '2026-03-22 01:44'
updated_date: '2026-03-22 01:56'
labels:
  - correctness
  - bug
  - data-loss
milestone: m-0
dependencies: []
references:
  - src/NHibernate.Extensions.AsSplitQuery/SplitQueryExecutor.cs
  - src/NHibernate.Extensions.AsSplitQuery/FetchPathOrganizer.cs
parent_task_id: TASK-1
priority: high
---

## Description

<!-- SECTION:DESCRIPTION:BEGIN -->
**Issue #5 — Correctness Bug: Silent Data Loss**

`SplitQueryExecutor` stores entities from different types in a single `Dictionary<object, object>` keyed by their entity ID. If an `Order` with ID=1 and a `Phase` with ID=1 both exist, only the first one stored wins — the second is silently dropped via the `ContainsKey` check.

This dictionary is used by `FetchPathOrganizer.FindParentEntities` to locate parents for nested fetches. If an ID collision across entity types causes an entity to be missing, nested fetch hydration will silently produce incomplete results.

**Current code in `_addChildEntitiesToProcessed` (line 187-200):**
```csharp
foreach (var child in childResults)
{
    var persister = sessionImpl.GetEntityPersister(child.GetType().FullName, child);
    var key = persister.GetIdentifier(child);
    if (!allEntities.ContainsKey(key))
        allEntities[key] = child;
}
```

**Also in `_initializeProcessedEntities` (line 104-116):**
```csharp
var processed = new Dictionary<object, object>();
foreach (var entity in entities)
{
    var persister = sessionImpl.GetEntityPersister(entity.GetType().FullName, entity);
    var key = persister.GetIdentifier(entity);
    processed[key] = entity;
}
```

**What needs to happen:**
Change the dictionary key to a composite of `(Type, object)` so that `(Order, 1)` and `(Phase, 1)` are distinct entries. This affects:
- `_initializeProcessedEntities` — key construction
- `_addChildEntitiesToProcessed` — key construction
- `FetchPathOrganizer.FindParentEntities` — entity lookup
- Any other code that reads from this dictionary
<!-- SECTION:DESCRIPTION:END -->

## Acceptance Criteria
<!-- AC:BEGIN -->
- [ ] #1 processedEntities dictionary uses a composite key that includes entity type, preventing cross-type ID collisions
- [ ] #2 An Order with ID=1 and a Phase with ID=1 are both stored and retrievable independently
- [ ] #3 FindParentEntities correctly locates parent entities even when child entities share the same numeric ID
- [ ] #4 New test creates a 3-level hierarchy (Order->Phase->Downtime) where entities at different levels share the same integer IDs, and verifies all collections are fully hydrated
- [ ] #5 All existing tests continue to pass
<!-- AC:END -->

## Implementation Notes

<!-- SECTION:NOTES:BEGIN -->
Bug fix — first-shot attempt. Change dictionary key from raw ID to (Type, ID) tuple across SplitQueryExecutor and FetchPathOrganizer.
<!-- SECTION:NOTES:END -->
