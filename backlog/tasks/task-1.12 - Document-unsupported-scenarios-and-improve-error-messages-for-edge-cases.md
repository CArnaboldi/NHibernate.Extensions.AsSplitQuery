---
id: TASK-1.12
title: Document unsupported scenarios and improve error messages for edge cases
status: Done
assignee: []
created_date: '2026-03-22 01:45'
updated_date: '2026-03-22 02:16'
labels:
  - documentation
  - error-messages
  - testing
milestone: m-0
dependencies: []
references:
  - src/NHibernate.Extensions.AsSplitQuery/EntityMapper.cs
  - src/NHibernate.Extensions.AsSplitQuery/CollectionHydrator.cs
  - src/NHibernate.Extensions.AsSplitQuery/NHibernateLinqExtensions.cs
  - README.md
  - docs/EXAMPLES.md
parent_task_id: TASK-1
priority: medium
---

## Description

<!-- SECTION:DESCRIPTION:BEGIN -->
**Issue #12 — Underdocumented Limitations and Poor Error Messages**

The library has several known limitations that are either not documented or documented only in fine print:

1. **Composite foreign keys**: Throws `NotSupportedException` in `EntityMapper` but this limitation is barely mentioned in docs
2. **Collection types**: Only `Set` mappings work (see TASK-1.6 for the fix); currently crashes with an opaque reflection error instead of a clear message
3. **Singular Fetch/ThenFetch**: The `IsCollection = false` path in `CollectionHydrator` handles single references but has zero tests — its correctness is unverified
4. **FirstAsync/SingleAsync with fetches**: The README remarks section mentions "FirstAsync() and SingleAsync() may not load all collections" — this is a critical limitation that needs prominent documentation, not a parenthetical note

**What needs to happen:**
1. Add integration tests for singular `Fetch`/`ThenFetch` (non-collection eager loading) to verify the `IsCollection = false` path works
2. If singular fetch doesn't work correctly, either fix it or throw `NotSupportedException` with a clear message
3. Update README.md with a prominent **Limitations** section that lists all unsupported scenarios with clear explanations
4. Improve all `NotSupportedException` and `InvalidOperationException` messages to include actionable guidance (what failed, why, what to do instead)
5. Ensure NuGet package description mentions key limitations
<!-- SECTION:DESCRIPTION:END -->

## Acceptance Criteria
<!-- AC:BEGIN -->
- [ ] #1 Integration tests exist for singular Fetch/ThenFetch (non-collection references) verifying the IsCollection=false path
- [ ] #2 If singular fetch is broken, it either works correctly or throws NotSupportedException with a clear message
- [ ] #3 README.md has a prominent Limitations section (not buried in remarks) listing: composite FK limitation, supported collection types, singular fetch status, async behavior caveat
- [ ] #4 All exception messages in the library include: what entity/property/type failed, why it failed, and what the user should do about it
- [ ] #5 docs/EXAMPLES.md includes examples demonstrating correct usage patterns and warns about unsupported patterns
- [ ] #6 All existing tests pass
<!-- AC:END -->

## Implementation Notes

<!-- SECTION:NOTES:BEGIN -->
trivial — skipping brainstorm/plan. Update README with prominent Limitations section, improve error messages in EntityMapper.
<!-- SECTION:NOTES:END -->
