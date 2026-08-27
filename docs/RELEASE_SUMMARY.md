# Release Summary

Current state of the package. For the change history see [CHANGELOG.md](CHANGELOG.md).

## Package

| | |
|---|---|
| Package ID | NHibernate.Extensions.AsSplitQuery |
| Version | 1.1.0 |
| Target framework | net8.0 |
| NHibernate | 5.5.2 or higher |
| License | MIT |
| Symbols | snupkg, sources embedded, SourceLink to GitHub |

## What It Does

`AsSplitQuery()` makes an NHibernate LINQ query load each eagerly fetched collection with its own
statement instead of a join. The rows transferred grow with the sum of the collection sizes rather
than their product, and paging applies to root entities rather than to joined rows.

## What Works

- `FetchMany` / `ThenFetchMany` at any depth, and any number of sibling fetch paths
- All terminal operators: `ToList`, `First`, `FirstOrDefault`, `Single`, `SingleOrDefault`, and
  their async variants — asynchronous execution is genuinely asynchronous
- `Where`, `OrderBy`, `Skip`, `Take`
- Scalar and projection queries (`Count`, `Any`, `Select`), executed directly
- Reference fetches (`Fetch`, `ThenFetch`), kept in the root query
- Collection fetches nested under a reference fetch
- Transactions, dirty checking, rollback: hydration leaves the persistence context in the state
  NHibernate's own collection loader would have left it in, so flushing after a split query writes
  nothing the caller did not change
- Large result sets: parent identifiers are batched, so no statement exceeds the database's
  parameter limit

## What Is Refused

Any mapping whose contents a plain child query could not reproduce is rejected with a
`NotSupportedException` naming the collection and the reason — never hydrated with different
contents:

unidirectional one-to-many, many-to-many, element collections, arrays, indexed collections (list
with an index column, map), composite foreign keys, and collections carrying `order-by` or a
`where` fragment in the mapping.

## Verification

44 integration tests against real NHibernate on an in-memory SQLite database. Collections are mapped
**lazy**, so the split path is genuinely exercised, and an interceptor asserts the statements
actually issued and that a flush after hydration writes nothing.

```bash
dotnet test
```

## Known Gaps

1. Collection hydration writes the backing field of NHibernate's persistent collection wrappers by
   reflection (`WrappedSet`, `WrappedList`, `bag`). These are internals of NHibernate 5.5 and are not
   part of its public contract; a future NHibernate release could rename them. The failure would be a
   clear `InvalidOperationException` at query time, not silent corruption, and the suite would catch
   it on a version bump.
2. Single target framework (net8.0).
3. Collection-level filters enabled with `session.EnableFilter` apply to the child query as ordinary
   entity filters, which is not always identical to how NHibernate applies them to a join fetch.
