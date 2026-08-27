---
id: TASK-2
title: >-
  Fix persistence-context corruption, IN-clause explosion and silent
  under-hydration in AsSplitQuery
status: Review
assignee: []
created_date: '2026-08-27 23:04'
updated_date: '2026-08-27 23:20'
labels: []
milestone: m-1
dependencies: []
references:
  - docs/CHANGELOG.md
  - docs/RELEASE_SUMMARY.md
  - docs/session-diary.md
  - src/NHibernate.Extensions.AsSplitQuery/CollectionInitializer.cs
  - src/NHibernate.Extensions.AsSplitQuery/CollectionFetchValidator.cs
  - >-
    tests/NHibernate.Extensions.AsSplitQuery.Tests/PersistenceContextSafetyTests.cs
priority: high
---

## Description

<!-- SECTION:DESCRIPTION:BEGIN -->
Runtime probing on a *lazy* collection mapping (the realistic production case) exposed defects the shipped test suite cannot see, because `SplitQueryTestBase` maps every collection `CollectionLazy.NoLazy`. With NoLazy the collections are already initialized when the root query returns, the level guard short-circuits, and the library performs no work at all — all 26 tests pass without exercising the split path.

Evidence gathered (probe runs, in-memory SQLite, lazy mapping):
- P12/P13: clean session, `FetchMany` + `AsSplitQuery` + `Flush()` -> `NHibernate.AssertionFailure: no collection snapshot for orphan delete`. The library populates the collection and calls `AfterInitialize`, but never calls `CollectionEntry.PostInitialize`, so the entry keeps a null snapshot.
- P9: 1500 root rows produce a single child query with 1500 `?` parameters in one IN list. Exceeds SQL Server's 2100-parameter limit and Oracle's 1000-item IN limit; also thrashes the query plan cache.
- P7: when the FIRST parent's collection is already initialized, the whole fetch level is skipped and every other parent stays unhydrated.
- P2/P3: `.Count()` / `.Select(projection)` after `AsSplitQuery()` with a fetch -> `MappingException: No persister for: System.Int32 / System.String`.
- P4: `Fetch(x =&gt; x.ManyToOneRef)` -> `InvalidOperationException: Could not find collection metadata`. `SingleReferenceHydrator` is unreachable dead code.
- P1: the core split mechanism itself is sound (3 statements for a two-level fetch over 3 roots).
<!-- SECTION:DESCRIPTION:END -->

## Acceptance Criteria
<!-- AC:BEGIN -->
- [x] #1 Test mappings use lazy collections so the suite actually exercises the split path
- [x] #2 Split query followed by Flush() on a clean session produces no exception and no spurious writes
- [x] #3 Parent IDs are chunked so no single child query exceeds a configurable batch size (default 500)
- [x] #4 Parents whose collection is already initialized are skipped individually; the remaining parents are still hydrated
- [x] #5 Scalar and projection queries after AsSplitQuery() delegate to the underlying provider instead of throwing
- [x] #6 Fetch/ThenFetch on a many-to-one reference no longer throws
- [x] #7 Result list is built from the expression element type, not the first row's runtime type
- [x] #8 ReflectionCache no longer keeps ISessionFactory instances alive
- [x] #9 Dead code removed (NestedFetches, unreachable hydrator)
- [x] #10 README/EXAMPLES limitations match the code's actual behaviour
<!-- AC:END -->

## Final Summary

<!-- SECTION:FINAL_SUMMARY:BEGIN -->
Released as 1.1.0. Root cause of the flush corruption: the hydrated collection was marked initialized via `AfterInitialize` but its `CollectionEntry` never received a snapshot, because `CollectionEntry.PostInitialize` was never called — NHibernate's own `CollectionLoadContext` does both. Every probe listed in the description now passes: 1500 roots produce 4 batched child queries of 500 parameters instead of one with 1500; a flush after a split query writes nothing; a pre-initialized first parent no longer suppresses the whole level; scalars, projections and reference fetches no longer throw.

Beyond the listed criteria, the audit added a guard that was not in the original scope but is the more important safety property: `CollectionFetchValidator` now refuses, with a `NotSupportedException` naming the collection and the reason, every mapping whose contents a plain child query cannot reproduce — unidirectional one-to-many, many-to-many, element collections, arrays, indexed collections, and collections carrying `order-by` or a `where` fragment. Before, those either threw an opaque error or silently returned a collection different from what a join fetch would have produced.

Async execution was rewritten from `Task.FromResult(sync)` to a genuine async path through the underlying provider, so `ToListAsync()` no longer holds a thread pool thread for the whole multi-query sequence.

Tests 26 -> 44, mappings switched from NoLazy to Lazy so the suite actually exercises the split path. Release build and pack are warning-free; three consecutive test runs green.

Left open and documented in RELEASE_SUMMARY.md: hydration still writes NHibernate 5.5 private fields (`WrappedSet`, `WrappedList`, `bag`), which would fail loudly rather than silently on a future NHibernate rename; and session-level filters on child queries are not proven equivalent to a join fetch's behaviour.
<!-- SECTION:FINAL_SUMMARY:END -->
