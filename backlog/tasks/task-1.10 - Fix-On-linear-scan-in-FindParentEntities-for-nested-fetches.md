---
id: TASK-1.10
title: Fix O(n) linear scan in FindParentEntities for nested fetches
status: Done
assignee: []
created_date: '2026-03-22 01:45'
updated_date: '2026-03-22 01:58'
labels:
  - performance
  - refactor
milestone: m-0
dependencies:
  - TASK-1.5
references:
  - src/NHibernate.Extensions.AsSplitQuery/FetchPathOrganizer.cs
  - src/NHibernate.Extensions.AsSplitQuery/SplitQueryExecutor.cs
parent_task_id: TASK-1
priority: medium
---

## Description

<!-- SECTION:DESCRIPTION:BEGIN -->
**Issue #10 — Performance: Linear Scan for Parent Entity Lookup**

`FetchPathOrganizer.FindParentEntities` (line 29-37) performs a linear scan through ALL processed entities checking `.GetType()` equality when resolving parents for nested fetches (depth > 0):

```csharp
public List<object> FindParentEntities(
    FetchPath path,
    List<object> rootResults,
    Dictionary<object, object> allEntities)
{
    return path.ParentPath == null
        ? rootResults
        : allEntities.Values.Where(e => e.GetType() == path.ParentEntityType).ToList();
}
```

For a 3-level hierarchy with thousands of entities, this is O(n) per fetch level per path. With the composite-key fix from TASK-1.5, the dictionary will be keyed by `(Type, Id)`, which makes it possible to filter by type more efficiently.

**What needs to happen:**
1. After TASK-1.5 changes the dictionary to `(Type, Id)` keys, leverage the type component to do O(1) lookups or maintain a secondary index by type
2. Alternative: maintain a `Dictionary<Type, List<object>>` alongside the main entity dictionary for O(1) type-based lookups
3. The fix should scale to thousands of entities across multiple types without degradation

**Note:** This task depends on TASK-1.5 (cross-type ID collision fix) since both touch the same data structure.
<!-- SECTION:DESCRIPTION:END -->

## Acceptance Criteria
<!-- AC:BEGIN -->
- [ ] #1 FindParentEntities no longer performs a linear scan over all processed entities
- [ ] #2 Parent entities for nested fetches are resolved via an indexed lookup (O(1) or O(k) where k = number of parents of the target type, not total entities)
- [ ] #3 A secondary data structure (e.g., Dictionary<Type, List<object>>) is maintained alongside the main entity store
- [ ] #4 All existing tests pass
- [ ] #5 New test with a large dataset (100+ orders, 500+ phases, 1500+ downtimes) verifies correctness of nested fetch hydration
<!-- AC:END -->

## Implementation Notes

<!-- SECTION:NOTES:BEGIN -->
trivial — skipping brainstorm/plan. Add secondary Dictionary<Type, List<object>> index for O(1) type-based lookups.
<!-- SECTION:NOTES:END -->
