---
id: TASK-1.7
title: Fix private method naming to follow .NET PascalCase conventions
status: Done
assignee: []
created_date: '2026-03-22 01:44'
updated_date: '2026-03-22 02:18'
labels:
  - code-quality
  - naming
  - refactor
milestone: m-0
dependencies: []
references:
  - src/NHibernate.Extensions.AsSplitQuery/SplitQueryExecutor.cs
  - src/NHibernate.Extensions.AsSplitQuery/CollectionHydrator.cs
  - src/NHibernate.Extensions.AsSplitQuery/ChildQueryBuilder.cs
  - src/NHibernate.Extensions.AsSplitQuery/FetchPathAnalyzer.cs
  - src/NHibernate.Extensions.AsSplitQuery/ExpressionRewriter.cs
  - src/NHibernate.Extensions.AsSplitQuery/EntityMapper.cs
  - src/NHibernate.Extensions.AsSplitQuery/ReflectionCache.cs
parent_task_id: TASK-1
priority: low
---

## Description

<!-- SECTION:DESCRIPTION:BEGIN -->
**Issue #7 — Inconsistent Naming Conventions**

All private methods throughout the codebase use `_camelCase` naming (e.g., `_isCollection`, `_buildFetchPath`, `_hydrateCollections`, `_extractParentIds`). This is not standard C# convention. .NET convention is PascalCase for all methods, with the `private` access modifier distinguishing visibility. The project's own CLAUDE.md mandates "follow .NET naming conventions (PascalCase methods)" — the entire codebase violates this rule.

**Scope:** Every private method in every source file needs renaming. This is a mechanical refactor but touches all files:
- `SplitQueryExecutor.cs` — ~15 private methods
- `CollectionHydrator.cs` — ~12 private methods
- `ChildQueryBuilder.cs` — ~7 private methods
- `FetchPathAnalyzer.cs` — ~6 private methods
- `ExpressionRewriter.cs` — ~1 private method
- `EntityMapper.cs` — ~2 private methods
- `FetchPathOrganizer.cs` — no private methods (clean)
- `ReflectionCache.cs` — ~6 private methods

**What needs to happen:**
Rename all `_camelCase` private methods to `PascalCase` across the entire codebase. This is purely a rename refactor — no logic changes.
<!-- SECTION:DESCRIPTION:END -->

## Acceptance Criteria
<!-- AC:BEGIN -->
- [ ] #1 All private methods across all source files use PascalCase (e.g., _isCollection becomes IsCollection, _buildFetchPath becomes BuildFetchPath)
- [ ] #2 No _camelCase method names remain in any .cs file under src/
- [ ] #3 No logic changes — this is a pure rename refactor
- [ ] #4 All existing tests pass without modification
- [ ] #5 Build produces zero new warnings
<!-- AC:END -->

## Implementation Notes

<!-- SECTION:NOTES:BEGIN -->
trivial — skipping brainstorm/plan. Rename all _camelCase private methods to PascalCase across all source files. Pure rename refactor.
<!-- SECTION:NOTES:END -->
