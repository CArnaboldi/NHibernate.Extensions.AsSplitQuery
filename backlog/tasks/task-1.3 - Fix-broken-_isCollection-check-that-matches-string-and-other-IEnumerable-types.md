---
id: TASK-1.3
title: Fix broken _isCollection check that matches string and other IEnumerable types
status: Done
assignee: []
created_date: '2026-03-22 01:43'
updated_date: '2026-03-22 01:54'
labels:
  - correctness
  - bug
milestone: m-0
dependencies: []
references:
  - src/NHibernate.Extensions.AsSplitQuery/SplitQueryExecutor.cs
parent_task_id: TASK-1
priority: high
---

## Description

<!-- SECTION:DESCRIPTION:BEGIN -->
**Issue #3 — Incorrect Type Check**

`SplitQueryExecutor._isCollection` (line 63) checks `result is IEnumerable` to distinguish between "query returned a list of entities" vs "query returned a single entity." This is wrong because `string`, and any entity implementing `IEnumerable`, will match.

**Current code:**
```csharp
private bool _isCollection(object result) => result is IEnumerable;
```

**What needs to happen:**
Replace with a more precise check. Options:
- Check for `IEnumerable` but exclude `string` and other known false positives: `result is IEnumerable and not string`
- Check for the specific types NHibernate returns for collection results (e.g., `IList`, `IList<T>`)
- Inspect the expression tree's return type to determine if a collection or single entity was expected, rather than inspecting the result object

The expression-tree approach is the most robust — check whether the expression's return type is an `IEnumerable<T>` (collection query like `ToList`) vs a single `T` (scalar query like `First`/`Single`).
<!-- SECTION:DESCRIPTION:END -->

## Acceptance Criteria
<!-- AC:BEGIN -->
- [ ] #1 _isCollection no longer returns true for string values
- [ ] #2 _isCollection no longer returns true for single entities that happen to implement IEnumerable
- [ ] #3 Collection queries (ToList, ToListAsync) still correctly identified as collections
- [ ] #4 Single-entity queries (First, Single, FirstOrDefault, SingleOrDefault) correctly identified as non-collections
- [ ] #5 Test exists with an entity type that implements IEnumerable to verify it is NOT treated as a collection result
- [ ] #6 All existing tests continue to pass
<!-- AC:END -->

## Implementation Notes

<!-- SECTION:NOTES:BEGIN -->
trivial — skipping brainstorm/plan. Fix: use expression return type instead of runtime type check.
<!-- SECTION:NOTES:END -->
