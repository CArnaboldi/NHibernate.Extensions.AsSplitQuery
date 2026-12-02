# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [2.0.0] - not yet released

A rewrite on NHibernate's public API only. NHibernate itself populates every collection with its own `FetchMany`;
the library no longer replaces the query provider, writes collection internals or reflects on NHibernate types.

### Changed (breaking)
- `AsSplitQuery()` comes last, after `Skip`/`Take`, and returns `SplitQuery<T>`, which offers only `ToList`,
  `First`, `FirstOrDefault`, `Single`, `SingleOrDefault`, their async variants and `ToFuture`. Operators after it
  no longer compile; counts and projections run on the plain query.
- `AsSplitQueryOptions` is removed: lots of roots are sized automatically (at most 1,000 roots, and 2,000 ÷ fetched
  collections roots per round trip).
- Refused with a `NotSupportedException` before any SQL runs: operators outside the allow-list (`Where`, `OrderBy`,
  `OrderByDescending`, `ThenBy`, `ThenByDescending`, `Skip`, `Take`, `Distinct`, `Fetch`, `FetchMany`, `ThenFetch`,
  `ThenFetchMany`), `FetchLazyProperties`, queries not created by `ISession.Query<T>()`, queries on a collection
  (`order.Lines.AsQueryable()`), LINQ providers other than NHibernate's default, stateless sessions, and a
  collection fetched with `Fetch` or `ThenFetch` instead of `FetchMany` or `ThenFetchMany`.
- Collections below the roots are loaded by querying their owners: an owner hidden by its own class filter (a
  soft-deleted customer still referenced by an order) leaves its collections to lazy loading.

### Added
- Every collection kind: sets, bags, lists, idbags, many-to-many, element collections, maps, unidirectional
  one-to-many, at any depth, in self-referencing trees and class hierarchies; roots and owners with composite keys.
  Collections with `order-by` or `where` in the mapping are no longer refused: NHibernate's fetch applies them.
- Collections under shared owners (`Fetch(o => o.Customer).ThenFetchMany(c => c.Contacts)`) and bags in the middle
  of a fetch chain are loaded without duplicates — a single NHibernate fetch query duplicates them.
- References fetched under a collection are loaded with that collection's query (no N+1).
- `ToFuture()`: the root query joins the session's batch of futures, so a count and a page share one round trip.
- `WithOptions(...)` applies to every query the library runs.
- All collection queries of a lot travel in one round trip: a page that fits in one lot takes two round trips
  whatever the number of collections.
- `First`, `Single` and their variants keep a `Take` of the caller's own (`OrderByDescending(...).Take(1)`
  then `Single()` returns the row instead of throwing).

### Removed
- The replacement query provider, the manual collection initializer, the mapping validator and the reflection
  caches of 1.x.

## [1.1.0] - 2026-08-28

Correctness release. The 1.0.0 test suite mapped every collection `NoLazy`, so the collections were
already initialized when the root query returned and the library short-circuited without doing any
work: the suite was green while exercising almost nothing. Re-running it against lazy mappings —
the realistic case — exposed the defects below.

### Fixed
- **Session corruption after a split query.** A hydrated collection was marked initialized but its
  `CollectionEntry` never received a snapshot, so the next `Flush()` failed with
  `NHibernate.AssertionFailure: no collection snapshot for orphan delete`. The entry is now
  completed with `CollectionEntry.PostInitialize`, as NHibernate's own collection loader does.
- **Unbounded `IN` clause.** Every parent identifier went into a single child query, so 1500 root
  rows produced 1500 parameters — past SQL Server's 2100-parameter limit and Oracle's 1000-item
  `IN` list, and one plan-cache entry per result-set size. Identifiers are now batched
  (`AsSplitQueryOptions.ParentIdBatchSize`, default 500).
- **Silent under-hydration.** Only the first parent was tested for an already-loaded collection; if
  it was loaded, the whole fetch level was skipped and every other parent stayed unhydrated. Each
  parent is now evaluated on its own.
- **Crash on scalar and projection queries.** `Count()`, `Any()` or `Select(...)` after
  `AsSplitQuery()` threw `MappingException: No persister for: System.Int32 / System.String`. Such
  queries are now executed directly.
- **Crash on reference fetches.** `Fetch(x => x.SomeReference)` threw looking for collection
  metadata that cannot exist. Reference fetches now stay in the root query, where a single-valued
  join costs nothing, and the dead single-reference hydrator was removed.
- **Fake async.** `ExecuteAsync` wrapped synchronous execution in `Task.FromResult`, holding a
  thread pool thread for the whole multi-query sequence. Root and child queries now go through the
  underlying provider's asynchronous path.
- **Polymorphic result sets.** The result list was typed after the first row's runtime type, which
  rejected every other subclass; it is now built from the expression's element type. Entity types
  are resolved through the proxy where needed, and a fetch declared on a base type finds subclass
  instances.
- **Foreign key column ambiguity.** A scalar property mapped to the same column as the many-to-one
  could be picked as the back reference; only an actual reference to the parent is accepted now.
- **Static cache retaining session factories.** The identifier-property cache keyed on
  `ISessionFactory` kept every disposed factory and its metamodel alive; it now uses a weak table.

### Added
- Explicit refusal, with a `NotSupportedException` naming the collection and the reason, of mappings
  a split query cannot reproduce faithfully: unidirectional one-to-many, many-to-many, element
  collections, arrays, indexed collections, parents with a composite identifier, and collections
  carrying `order-by` or a `where` fragment. Previously these either threw an opaque error or returned a collection that quietly
  differed from a join fetch.
- `AsSplitQueryOptions.ParentIdBatchSize` to tune the child query batch size.
- Support for a collection fetch nested under a reference fetch
  (`Fetch(x => x.Ref).ThenFetchMany(r => r.Items)`).
- Tests asserting statements issued and flush cleanliness, on lazy mappings.

### Changed
- Collections already initialized in the session are left untouched instead of being cleared and
  re-populated, which could discard unflushed changes.
- README and package metadata corrected: the package targets net8.0 only (not .NET 6.0 or .NET
  Standard 2.1), and the unmeasured "50-100x faster" claim is replaced by the row counts, which are
  what the technique actually changes.

## [1.0.0] - 2025-11-08

### Added
- Initial release of NHibernate.Extensions.AsSplitQuery
- `AsSplitQuery()` extension method for `IQueryable<T>`
- Support for `FetchMany()` and `ThenFetchMany()` operations
- Automatic collection hydration with proper NHibernate session management
- Thread-safe reflection caching for optimal performance
- Full async support (`ToListAsync()`, `FirstAsync()`, etc.)
- Compatibility with .NET 6.0, .NET 8.0, and .NET Standard 2.1
- Comprehensive XML documentation
- Integration tests with SQLite in-memory database
- Support for complex nested collections
- Automatic deduplication of queries when multiple fetch paths target the same collection

### Features
- Prevents cartesian product explosion in eager loading scenarios
- 50-100x performance improvement for queries with multiple nested collections
- Seamless integration with existing NHibernate LINQ queries
- Works with transactions, dirty checking, and rollback
- Compatible with all LINQ operators (`Where`, `OrderBy`, `Skip`, `Take`, etc.)

### Known Limitations
- `FirstAsync()` and `SingleAsync()` may not load all nested collections (use `ToListAsync().FirstOrDefault()` as workaround)
- Composite foreign keys are not supported
- Requires NHibernate 5.5.0 or higher

[Unreleased]: https://github.com/CArnaboldi/NHibernate.Extensions.AsSplitQuery/compare/v1.1.0...HEAD
[2.0.0]: https://github.com/CArnaboldi/NHibernate.Extensions.AsSplitQuery/compare/v1.1.0...v2-public-api
[1.1.0]: https://github.com/CArnaboldi/NHibernate.Extensions.AsSplitQuery/releases/tag/v1.1.0
[1.0.0]: https://github.com/CArnaboldi/NHibernate.Extensions.AsSplitQuery/releases/tag/v1.0.0
