---
id: TASK-1.8
title: >-
  Deduplicate FetchMethodNames HashSet shared by ExpressionRewriter and
  FetchPathAnalyzer
status: Done
assignee: []
created_date: '2026-03-22 01:45'
updated_date: '2026-03-22 01:55'
labels:
  - code-quality
  - dry
  - refactor
milestone: m-0
dependencies: []
references:
  - src/NHibernate.Extensions.AsSplitQuery/ExpressionRewriter.cs
  - src/NHibernate.Extensions.AsSplitQuery/FetchPathAnalyzer.cs
parent_task_id: TASK-1
priority: low
---

## Description

<!-- SECTION:DESCRIPTION:BEGIN -->
**Issue #8 — Duplicated Code (DRY Violation)**

The exact same `HashSet<string>` of fetch method names is defined in two separate files:

**`ExpressionRewriter.cs` (line 13-18):**
```csharp
private static readonly HashSet<string> FetchMethodNames = new()
{
    nameof(EagerFetchingExtensionMethods.Fetch),
    nameof(EagerFetchingExtensionMethods.FetchMany),
    nameof(EagerFetchingExtensionMethods.ThenFetch),
    nameof(EagerFetchingExtensionMethods.ThenFetchMany)
};
```

**`FetchPathAnalyzer.cs` (line 21-27):** — identical definition.

Both classes also have nearly identical `_isFetchMethod` helper methods.

**What needs to happen:**
1. Extract the shared `FetchMethodNames` into a single shared location (e.g., a static helper class like `FetchMethodHelper` or a constants class)
2. Extract the `_isFetchMethod` logic into the same shared location since both classes do the same check (IsGenericMethod + name in set + DeclaringType == EagerFetchingExtensionMethods)
3. Update both `ExpressionRewriter` and `FetchPathAnalyzer` to use the shared definition
<!-- SECTION:DESCRIPTION:END -->

## Acceptance Criteria
<!-- AC:BEGIN -->
- [ ] #1 FetchMethodNames is defined in exactly one place, not two
- [ ] #2 The IsFetchMethod check logic is defined in exactly one place
- [ ] #3 Both ExpressionRewriter and FetchPathAnalyzer use the shared definition
- [ ] #4 No behavior change — pure deduplication refactor
- [ ] #5 All existing tests pass
<!-- AC:END -->

## Implementation Notes

<!-- SECTION:NOTES:BEGIN -->
trivial — skipping brainstorm/plan. Extract shared FetchMethodNames + IsFetchMethod into FetchMethodHelper.
<!-- SECTION:NOTES:END -->
