# Release Summary

Current state of the package. For the change history see [CHANGELOG.md](CHANGELOG.md); for usage, the
[README](../README.md).

## Package

| | |
|---|---|
| Package ID | NHibernate.Extensions.AsSplitQuery |
| Version | 2.0.0 (not yet released) |
| Target framework | net8.0 |
| NHibernate | 5.5.2 or higher |
| License | MIT |
| Symbols | snupkg, sources embedded, SourceLink to GitHub |

## What It Does

`AsSplitQuery()` loads the roots of an NHibernate LINQ query with its filters, ordering and paging, then loads each
fetched collection with a query of its own, filtered on the roots just loaded and populated by NHibernate's own
`FetchMany`. A page takes two round trips whatever the number of collections.

## Verification

55 integration tests on SQLite and SQL Server, NHibernate 5.5.2 and 5.7.1. Every supported shape is compared with
the graph NHibernate's lazy loading produces in a fresh session, bag duplicates included, and walking the loaded
graph must issue no SQL. One test per refused shape; a source scan keeps NHibernate's implementation namespaces out
of the library.

## Known Gaps

1. The one contact beyond public LINQ: for a bag or list below the roots, the owners are queried through a query
   source built on `DefaultQueryProvider.Session` (a public property). With another LINQ provider that shape is
   refused.
2. An owner hidden by its own class filter does not get such a collection eagerly; it loads lazily, correct.
3. Composite-key roots take one parameter per key column; very large pages can exceed SQL Server's parameter limit.
