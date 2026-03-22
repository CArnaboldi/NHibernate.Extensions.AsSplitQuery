---
id: TASK-1.1
title: 'Fix fake async: ExecuteAsync wraps synchronous execution in Task.FromResult'
status: Done
assignee: []
created_date: '2026-03-22 01:43'
updated_date: '2026-03-22 02:00'
labels:
  - correctness
  - async
  - api-honesty
milestone: m-0
dependencies: []
references:
  - src/NHibernate.Extensions.AsSplitQuery/SplitQueryProvider.cs
  - src/NHibernate.Extensions.AsSplitQuery/SplitQueryExecutor.cs
parent_task_id: TASK-1
priority: high
---

## Description

<!-- SECTION:DESCRIPTION:BEGIN -->
**Issue #1 — Misleading Async API**

`SplitQueryProvider.ExecuteAsync<TResult>` (line 55-58) wraps a fully synchronous `Execute<TResult>` call in `Task.FromResult`. Every child query in `SplitQueryExecutor` runs synchronously on the calling thread. Callers using `ToListAsync()` believe they get non-blocking I/O but actually block the thread for every database roundtrip.

**Current code:**
```csharp
public Task<TResult> ExecuteAsync<TResult>(Expression expression, CancellationToken cancellationToken)
{
    cancellationToken.ThrowIfCancellationRequested();
    return Task.FromResult(Execute<TResult>(expression));
}
```

**What needs to happen:**
Either implement true async execution through the entire pipeline (SplitQueryExecutor, child query execution, collection hydration) using NHibernate's async APIs, or — if true async is infeasible due to NHibernate LINQ provider limitations — clearly document that async is not truly non-blocking and consider wrapping in `Task.Run` with a clear comment explaining why.

**Key files:**
- `SplitQueryProvider.cs` — the async entry point
- `SplitQueryExecutor.cs` — the orchestrator that runs all queries synchronously
- `ChildQueryBuilder.cs` — builds queries that are executed synchronously via `_underlyingProvider.Execute()`

**Investigation needed:** Check if `INhQueryProvider` exposes async execution methods that could be leveraged. Check NHibernate source for `DefaultQueryProvider.ExecuteAsync` to understand what true async support looks like.
<!-- SECTION:DESCRIPTION:END -->

## Acceptance Criteria
<!-- AC:BEGIN -->
- [ ] #1 ExecuteAsync either uses true async I/O for all database roundtrips (root query + all child queries), or is clearly documented as synchronous-over-async with rationale
- [ ] #2 If true async is implemented: all queries use NHibernate's async execution path and CancellationToken is propagated through the entire pipeline
- [ ] #3 If true async is infeasible: XML doc comments on ExecuteAsync clearly state the limitation, and README/EXAMPLES.md mention this caveat
- [ ] #4 Existing async tests (ToListAsync, FirstAsync, SingleAsync, etc.) continue to pass
- [ ] #5 New test verifies CancellationToken is respected (throws OperationCanceledException when pre-cancelled)
<!-- AC:END -->

## Implementation Notes

<!-- SECTION:NOTES:BEGIN -->
Bug fix — first-shot. NHibernate's DefaultQueryProvider itself wraps sync in Task.FromResult for ExecuteAsync. True async is infeasible since we call _underlyingProvider.Execute() synchronously. Solution: document the limitation clearly in XML docs and README.
<!-- SECTION:NOTES:END -->
