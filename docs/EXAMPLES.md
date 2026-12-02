# Examples

All examples use `using NHibernate.Linq;` and `using NHibernate.Extensions.AsSplitQuery;`.

## A page of roots with several collections

```csharp
var orders = await session.Query<Order>()
    .Where(o => o.OrderDate > DateTime.Today.AddMonths(-3))
    .OrderByDescending(o => o.OrderDate).ThenBy(o => o.Id)
    .FetchMany(o => o.Lines).ThenFetchMany(l => l.Components)
    .FetchMany(o => o.Shipments).ThenFetchMany(s => s.Packages)
    .FetchMany(o => o.Notes)
    .Skip(20).Take(10)
    .AsSplitQuery()
    .ToListAsync();

// Trip 1: the 10 orders of the page.
// Trip 2: five queries sent together — Lines, Components, Shipments, Packages, Notes —
//         each filtered on the 10 orders just loaded.
```

## References

A reference fetched from the root stays in the root query; a reference fetched under a collection comes with that
collection's query, so there is no N+1:

```csharp
var orders = session.Query<Order>()
    .Fetch(o => o.Customer)                              // join in the root query
    .FetchMany(o => o.Lines).ThenFetch(l => l.Product)   // products come with the lines
    .AsSplitQuery()
    .ToList();
```

## A collection under a shared owner

Several orders can share a customer. The contacts are loaded once per customer, never once per order:

```csharp
var orders = session.Query<Order>()
    .Fetch(o => o.Customer).ThenFetchMany(c => c.Contacts)
    .OrderBy(o => o.Id).Take(100)
    .AsSplitQuery()
    .ToList();
```

## One root

```csharp
var order = await session.Query<Order>()
    .Where(o => o.Id == orderId)
    .FetchMany(o => o.Lines).ThenFetchMany(l => l.Discounts)
    .AsSplitQuery()
    .SingleOrDefaultAsync();   // null when there is none; the graph is loaded when there is one
```

## Total and page in one round trip

```csharp
var query = session.Query<Order>().Where(o => o.Status == OrderStatus.Open);

var total = query.ToFutureValue(q => q.LongCount());
var page = query.OrderBy(o => o.Id)
    .FetchMany(o => o.Lines)
    .Skip(pageIndex * pageSize).Take(pageSize)
    .AsSplitQuery()
    .ToFuture();

var rows = await page.GetEnumerableAsync();   // trip 1: count and roots; trip 2: lines
var count = total.Value;
```

## Query options

```csharp
var report = session.Query<Order>()
    .WithOptions(o => o.SetReadOnly(true).SetTimeout(60))
    .FetchMany(o => o.Lines)
    .AsSplitQuery()
    .ToList();   // roots and lines are read-only; every query gets the timeout
```

## What is refused

```csharp
// Throws NotSupportedException from AsSplitQuery(), before any SQL: a projection is not an entity graph.
session.Query<Order>().Select(o => o).FetchMany(o => o.Lines).AsSplitQuery();

// Does not compile: AsSplitQuery() comes last.
session.Query<Order>().FetchMany(o => o.Lines).AsSplitQuery().Where(o => o.Id > 10);

// Count, Any and projections belong to the plain query.
var count = session.Query<Order>().Count();
```
