# NHibernate.Extensions.AsSplitQuery

[![NuGet](https://img.shields.io/nuget/v/NHibernate.Extensions.AsSplitQuery.svg)](https://www.nuget.org/packages/NHibernate.Extensions.AsSplitQuery/)
[![Downloads](https://img.shields.io/nuget/dt/NHibernate.Extensions.AsSplitQuery.svg)](https://www.nuget.org/packages/NHibernate.Extensions.AsSplitQuery/)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](https://opensource.org/licenses/MIT)

**Eager-load any NHibernate LINQ graph, with paging, without cartesian explosion.**

Write `Fetch`, `FetchMany`, `ThenFetch` and `ThenFetchMany` freely, page the roots with `Skip`/`Take`, and add
one call. Like Entity Framework Core's `AsSplitQuery()`, the library loads each fetched collection with a query of
its own, so sibling collections never multiply each other's rows and paging counts roots, not joined rows.

- **Only NHibernate's public API.** NHibernate itself populates every collection, with its own `FetchMany`; the
  library never touches the session's internals.
- **Correct by construction.** No child or grandchild lost, no duplicate added to a bag, no N+1 — checked against
  NHibernate's own lazy loading for every supported shape.
- **Two round trips for a page**, whatever the number of collections; futures, query options and async included.
- **Loud on what it cannot do.** Unsupported query shapes throw a `NotSupportedException` before any SQL runs.

## Installation

```bash
dotnet add package NHibernate.Extensions.AsSplitQuery
```

## Usage

```csharp
using NHibernate.Extensions.AsSplitQuery;
using NHibernate.Linq;

var page = await session.Query<Order>()
    .Where(o => o.Customer.Country == "IT")
    .OrderByDescending(o => o.OrderDate).ThenBy(o => o.Id)
    .Fetch(o => o.Customer).ThenFetchMany(c => c.Contacts)
    .FetchMany(o => o.Lines).ThenFetchMany(l => l.Components)
    .FetchMany(o => o.Lines).ThenFetch(l => l.Product)
    .FetchMany(o => o.Notes)
    .Skip(50).Take(50)
    .AsSplitQuery()
    .ToListAsync(cancellationToken);
```

`AsSplitQuery()` comes **last**, after `Skip`/`Take`, and returns a `SplitQuery<T>` that offers only terminal
methods:

| Method | Result |
|---|---|
| `ToList()`, `ToListAsync()` | the roots, in query order, with their fetched graph loaded |
| `First()`, `FirstOrDefault()`, `Single()`, `SingleOrDefault()` and their `…Async` variants | same semantics as LINQ; the graph of the returned root is loaded |
| `ToFuture()` | a `SplitFuture<T>`: the roots join the session's batch of futures, the collections load on the first read |

An operator written after `AsSplitQuery()` does not compile, instead of silently running in memory. Counts, `Any`
and projections belong to the plain query:

```csharp
var query = session.Query<Order>().Where(o => o.Code.StartsWith("ORD"));
var total = query.ToFutureValue(q => q.LongCount());
var page = query.OrderBy(o => o.Id).FetchMany(o => o.Lines).Skip(50).Take(50).AsSplitQuery().ToFuture();

var orders = await page.GetEnumerableAsync(cancellationToken);   // count and roots in one trip, lines in the second
```

Query options set with `WithOptions` (read-only, timeout, cache, comment, flush mode) apply to every query the
library runs.

## How It Works

1. The query is checked against an allow-list and its fetches are read into a tree.
2. The **root query** is the caller's query without the fetch chains that reach a collection: filters, ordering,
   paging and reference-only fetches stay as written. It returns the roots.
3. **One query per fetched collection** starts from the roots just loaded (`roots.Contains(x)`), walks the caller's
   own selectors to the collection's owners, and fetches the collection with NHibernate's `FetchMany`, together
   with the references fetched under it.
4. The collection queries are sent as futures in one round trip, per lot of roots. A lot holds at most 1,000 roots
   and 2,000 parameters across its queries, inside every database's limits.

A bag or list below the roots may have owners shared by several roots (two orders of the same customer); fetching
it along the path from the roots would add each element once per path. Such a collection is loaded by querying its
owners as entities, which are distinct by construction.

## Round Trips and Rows

Measured on SQL Server with 1,000 orders and a graph of 11 collections (set, bag, list, many-to-many, three levels,
shared owners):

| Query | Round trips | Rows | Data |
|---|---|---|---|
| Page of 50 orders, whole graph | 2 | 2,703 | 143 KB |
| Count + page of 50 orders with two collections, through `ToFuture()` | 2 | 363 | 23 KB |
| All 1,000 orders, whole graph, no paging | 7 | 55,419 | 2.9 MB |

The same page as a single NHibernate query is not possible (`Cannot simultaneously fetch multiple bags`), and with
sets only it transfers the product of the collection sizes. Without paging the number of round trips grows with
the number of lots (1 + roots ÷ lot size).

If your mappings already use `batch-size`, NHibernate's own batch fetching is an alternative: fewer rows, more round
trips (one per collection and batch).

## Supported Shapes

**Before `AsSplitQuery()`**: `Where`, `OrderBy`, `OrderByDescending`, `ThenBy`, `ThenByDescending`, `Skip`, `Take`,
`Distinct`, `Fetch`, `FetchMany`, `ThenFetch`, `ThenFetchMany`, in any order and repeated at will. Fetch selectors
must access a mapped property directly (`o => o.Lines`).

**Collections**: sets, bags, lists, idbags, many-to-many, element collections and maps, one-to-many uni- or
bidirectional, at any depth; roots with composite keys. Each collection is loaded by NHibernate's own fetch, which
applies the mapping's settings (list indexes, `order-by`, `where`) as it does for any fetch.

**Refused** with a `NotSupportedException` naming the problem, before any SQL runs:

| Shape | Why |
|---|---|
| `Select`, `SelectMany`, `GroupBy`, `Join`, `GroupJoin`, `OfType`, `Cast`, `Concat`, `Union`, `Reverse`, `DefaultIfEmpty`, `WithLock`, any other operator | the roots would no longer be the entities whose collections are fetched |
| A query not created by `ISession.Query<T>()` | there is no NHibernate session to load into |
| A query of an `IStatelessSession` | without an identity map, the collection queries cannot reach the roots |
| A fetch selector that is not a property access | NHibernate cannot fetch it either |
| A bag or list below the roots, with a LINQ provider other than NHibernate's default | querying its owners needs a query source on the session, which only the default provider carries |

## Behaviour Notes

- **Order**: the roots come in the order of the query. With `Skip`/`Take`, order by a unique key too
  (`.ThenBy(o => o.Id)`), as with any paged query.
- **Collections already loaded** in the session are left untouched, unsaved changes included. A flush right after
  a split query writes nothing.
- **Class filters** (`session.EnableFilter`) apply as with NHibernate alone. One difference: for a bag or list below
  the roots, an owner hidden by its own class filter does not get the collection eagerly; it loads lazily, with the
  right contents, when accessed.
- **Composite keys** take one parameter per key column: with very large pages of composite-key roots, the
  2,000-parameter budget of a lot can be exceeded on SQL Server; page smaller.
- **Second-level query cache**: with `SetCacheable(true)` NHibernate caches the identifiers of a query, not the
  collections it fetched, as for any fetch query.
- **Maps**: a fetch below a map's elements cannot be expressed with `ThenFetch`.

## Compatibility

- **NHibernate** 5.5.2 or higher (tested on 5.5.2 and 5.7.1)
- **.NET** 8.0 or higher
- **Databases**: tested on SQL Server and SQLite; the queries are ordinary NHibernate LINQ

## Migrating from 1.x

2.0 is a rewrite on NHibernate's public API and changes the call shape:

- Move `AsSplitQuery()` to the end of the query, after `Skip`/`Take`, and finish with one of its methods.
- `Count()`, `Any()`, `Select(...)` after `AsSplitQuery()` no longer compile: run them on the plain query.
- `AsSplitQueryOptions` is gone: lots are sized automatically.
- Mappings 1.x refused (unidirectional one-to-many, many-to-many, element collections, lists, maps, `order-by`,
  composite keys) are supported.
- Operators other than the allow-list above, and stateless sessions, are now refused instead of being passed through.

## Testing

```bash
dotnet test                                    # SQLite, NHibernate 5.7.1
dotnet test -p:NHibernateVersion=5.5.2         # oldest supported NHibernate
ASSPLIT_TEST_SQLSERVER="Server=localhost;Database=master;Integrated Security=true;TrustServerCertificate=true" dotnet test
```

Every supported shape is compared with the same graph loaded by NHibernate's lazy loading in a fresh session, bag
duplicates included, and walking the graph must issue no further SQL. With SQL Server the suite creates a database
named `probe_assplit_t…` and drops it at the end.

## License

MIT — see [LICENSE](LICENSE).

## Support

- [Report a bug](https://github.com/CArnaboldi/NHibernate.Extensions.AsSplitQuery/issues)
- [Request a feature](https://github.com/CArnaboldi/NHibernate.Extensions.AsSplitQuery/issues)
