---
id: TASK-1
title: 'Code Review Remediation: Fix all issues from comprehensive review'
status: Done
assignee: []
created_date: '2026-03-22 01:43'
updated_date: '2026-03-22 02:18'
labels:
  - code-review
  - quality
  - correctness
milestone: m-0
dependencies: []
references:
  - src/NHibernate.Extensions.AsSplitQuery/SplitQueryExecutor.cs
  - src/NHibernate.Extensions.AsSplitQuery/SplitQueryProvider.cs
  - src/NHibernate.Extensions.AsSplitQuery/CollectionHydrator.cs
  - src/NHibernate.Extensions.AsSplitQuery/ChildQueryBuilder.cs
  - src/NHibernate.Extensions.AsSplitQuery/EntityMapper.cs
  - src/NHibernate.Extensions.AsSplitQuery/FetchPathAnalyzer.cs
  - src/NHibernate.Extensions.AsSplitQuery/ExpressionRewriter.cs
  - src/NHibernate.Extensions.AsSplitQuery/ReflectionCache.cs
  - src/NHibernate.Extensions.AsSplitQuery/FetchPathOrganizer.cs
  - src/NHibernate.Extensions.AsSplitQuery/Models/FetchPath.cs
  - src/NHibernate.Extensions.AsSplitQuery/Models/SplitQueryable.cs
  - >-
    tests/NHibernate.Extensions.AsSplitQuery.Tests/AsSplitQueryIntegrationTests.cs
priority: high
---

## Description

<!-- SECTION:DESCRIPTION:BEGIN -->
A comprehensive code review identified 12 significant issues across correctness, API honesty, code quality, and maintainability. This parent task tracks the remediation of all issues. Issues range from critical correctness bugs (cross-type ID collision, swallowed exceptions) to misleading APIs (fake async), code quality violations (duplicated code, naming conventions), and architectural concerns (global static cache, hardcoded collection types).

Each subtask addresses one specific issue. Dependencies are noted where fixes interact.

**Source**: In-session code review performed 2026-03-22, covering all source files in src/NHibernate.Extensions.AsSplitQuery/.
<!-- SECTION:DESCRIPTION:END -->

## Implementation Notes

<!-- SECTION:NOTES:BEGIN -->
2026-03-22: Starting autonomous execution of all 12 subtasks. Baseline: 26/26 tests pass. Working in dependency order.

2026-03-22: All 12 subtasks completed. 26/26 tests pass. Zero build warnings.
<!-- SECTION:NOTES:END -->
