---
id: TASK-1.2
title: Fix swallowed exception in CollectionHydrator._callAfterInitialize
status: Done
assignee: []
created_date: '2026-03-22 01:43'
updated_date: '2026-03-22 01:53'
labels:
  - correctness
  - bug
  - exception-handling
milestone: m-0
dependencies: []
references:
  - src/NHibernate.Extensions.AsSplitQuery/CollectionHydrator.cs
parent_task_id: TASK-1
priority: high
---

## Description

<!-- SECTION:DESCRIPTION:BEGIN -->
**Issue #2 — Silent Exception Swallowing**

`CollectionHydrator._callAfterInitialize` (line 182-191) catches ALL exceptions from `persistentCollection.AfterInitialize(collectionPersister)` and silently discards them. The comment is in Italian: "Ignora eventuali errori - la collezione è comunque inizializzata."

If `AfterInitialize` throws, the collection state may be corrupt — but the caller will never know. This can cause data corruption bugs that manifest far from their cause, making them extremely difficult to diagnose.

**Current code:**
```csharp
private void _callAfterInitialize(IPersistentCollection persistentCollection, ICollectionPersister collectionPersister)
{
    try
    {
        persistentCollection.AfterInitialize(collectionPersister);
    }
    catch
    {
        // Ignora eventuali errori - la collezione è comunque inizializzata
    }
}
```

**What needs to happen:**
1. Investigate WHY `AfterInitialize` was throwing in the first place (check git history, reproduce if possible)
2. If specific, known-harmless exceptions exist, catch only those specific types with a clear comment explaining why they're safe to ignore
3. For all other exceptions, let them propagate — or wrap in an `AsSplitQueryException` with context about which collection/entity failed
4. Remove the Italian comment; all comments must be in English
<!-- SECTION:DESCRIPTION:END -->

## Acceptance Criteria
<!-- AC:BEGIN -->
- [ ] #1 Bare catch-all block is removed from _callAfterInitialize
- [ ] #2 If specific exceptions are caught, each has a comment in English explaining why it is safe to ignore, with a reference to the NHibernate behavior that causes it
- [ ] #3 Unknown/unexpected exceptions from AfterInitialize propagate to the caller with sufficient context (entity type, collection role name) for diagnosis
- [ ] #4 Italian comment is removed; all code comments are in English
- [ ] #5 Test exists that verifies collections are properly initialized after AfterInitialize succeeds
- [ ] #6 If a known-harmless exception case exists: test verifies that specific case is handled gracefully
<!-- AC:END -->

## Implementation Notes

<!-- SECTION:NOTES:BEGIN -->
trivial — skipping brainstorm/plan. Simple fix: remove bare catch-all, let exceptions propagate.
<!-- SECTION:NOTES:END -->
