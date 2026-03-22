---
id: TASK-1.9
title: >-
  Fix test isolation: shared static SQLite connection and no data cleanup
  between tests
status: Done
assignee: []
created_date: '2026-03-22 01:45'
updated_date: '2026-03-22 02:15'
labels:
  - testing
  - test-isolation
  - reliability
milestone: m-0
dependencies: []
references:
  - >-
    tests/NHibernate.Extensions.AsSplitQuery.Tests/AsSplitQueryIntegrationTests.cs
parent_task_id: TASK-1
priority: medium
---

## Description

<!-- SECTION:DESCRIPTION:BEGIN -->
**Issue #9 — Fragile Test Isolation**

The test suite has two isolation problems:

1. **Static shared connection**: `TestConnectionProvider.SharedConnection` is a static property. If xUnit runs multiple test classes in parallel (its default behavior), they'd share/overwrite this connection. Currently there's only one test class, but this is a time bomb for future test classes.

2. **No data cleanup between tests**: Each test creates entities (Orders, Phases, Downtimes) but never cleans them up. Tests rely on being run sequentially within the class and on data from previous tests not interfering. For example, `AsSplitQuery_WithPagination_ShouldWorkCorrectly` asserts specific order codes at specific positions — if another test's orders are present, pagination offsets change and assertions fail.

**What needs to happen:**
1. Each test should start with a clean database state. Options:
   - Recreate the schema before each test (simplest, since it's in-memory SQLite)
   - Wrap each test in a transaction that gets rolled back
   - Delete all data in a setup/teardown method
2. Remove the static `SharedConnection` pattern. Each test (or test class instance) should own its own connection and session factory. Since xUnit creates a new class instance per test by default, initializing in the constructor already gives per-test isolation — just don't use statics.
3. Ensure the test infrastructure supports future parallel test execution across multiple test classes
<!-- SECTION:DESCRIPTION:END -->

## Acceptance Criteria
<!-- AC:BEGIN -->
- [ ] #1 Each test starts with a clean, empty database — no leftover data from previous tests
- [ ] #2 TestConnectionProvider.SharedConnection is no longer a static shared property; each test class instance owns its own connection
- [ ] #3 Tests can run in any order without affecting each other's results
- [ ] #4 Running the full test suite 10 times in a row produces consistent results
- [ ] #5 Test infrastructure supports adding new test classes that can run in parallel without connection conflicts
- [ ] #6 All existing tests pass
<!-- AC:END -->

## Implementation Notes

<!-- SECTION:NOTES:BEGIN -->
Bug fix — first-shot. Each test class instance gets its own connection via constructor (xUnit creates new instance per test). Remove static SharedConnection, use instance field instead. Add data cleanup via schema recreation in constructor.
<!-- SECTION:NOTES:END -->
