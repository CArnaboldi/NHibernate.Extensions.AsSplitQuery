using FluentAssertions;
using NHibernate.Extensions.AsSplitQuery.Tests.Infrastructure;
using NHibernate.Linq;

namespace NHibernate.Extensions.AsSplitQuery.Tests;

/// <summary>
/// Every query shape a split query cannot reproduce is refused by AsSplitQuery() itself, before any SQL runs,
/// with a message that names what is not supported.
/// </summary>
[Collection(DatabaseCollection.Name)]
public class RefusedShapeTests(TestDatabase database)
{
    public static TheoryData<string, Func<ISession, IQueryable<Order>>> RefusedOperators => new()
    {
        { "Select", s => s.Query<Order>().Select(o => o) },
        { "SelectMany", s => s.Query<Order>().SelectMany(o => o.Lines.Select(l => l.Order!)) },
        { "GroupBy", s => s.Query<Order>().GroupBy(o => o.TenantId).Select(g => g.First()) },
        { "Join", s => s.Query<Order>().Join(s.Query<Customer>(), o => o.Customer, c => c, (o, c) => o) },
        { "GroupJoin", s => s.Query<Order>().GroupJoin(s.Query<Customer>(), o => o.Customer, c => c, (o, c) => o) },
        { "OfType", s => s.Query<Order>().OfType<Order>() },
        { "Cast", s => s.Query<Order>().Cast<Order>() },
        { "Concat", s => s.Query<Order>().Concat(s.Query<Order>()) },
        { "Union", s => s.Query<Order>().Union(s.Query<Order>()) },
        { "Reverse", s => s.Query<Order>().Reverse() },
        { "DefaultIfEmpty", s => s.Query<Order>().DefaultIfEmpty() },
        { "WithLock", s => s.Query<Order>().WithLock(LockMode.Upgrade) },
    };

    [Theory]
    [MemberData(nameof(RefusedOperators))]
    public void RefusedOperatorIsNamed(string name, Func<ISession, IQueryable<Order>> build)
    {
        using var session = database.OpenSession();

        _assertRefusedBeforeAnySql(() => build(session).AsSplitQuery(),
            $"AsSplitQuery() does not support the '{name}' operator. Before AsSplitQuery() use only Where, OrderBy, OrderByDescending, ThenBy, ThenByDescending, Skip, Take, Distinct, Fetch, FetchMany, ThenFetch and ThenFetchMany.");
    }

    [Fact]
    public void QueryNotCreatedBySessionIsRefused()
    {
        _assertRefusedBeforeAnySql(() => new List<Order>().AsQueryable().AsSplitQuery(),
            "AsSplitQuery() requires a query created by ISession.Query<T>().");
    }

    [Fact]
    public void QueryOnACollectionIsRefused()
    {
        // NHibernate runs every query built on a collection's provider as a filter of that collection.
        using var session = database.OpenSession();
        var order = session.Get<Order>(3)!;

        _assertRefusedBeforeAnySql(() => order.Lines.AsQueryable().FetchMany(l => l.Discounts).AsSplitQuery(),
            "AsSplitQuery() does not support a query on a collection; query its elements from the session instead, such as session.Query<TElement>().Where(...).");
    }

    [Fact]
    public void StatelessSessionIsRefused()
    {
        using var session = database.Factory.OpenStatelessSession();

        _assertRefusedBeforeAnySql(() => session.Query<Order>().FetchMany(o => o.Lines).AsSplitQuery(),
            "AsSplitQuery() requires a stateful ISession: a stateless session does not share entity instances between queries.");
    }

    [Fact]
    public void FetchSelectorThatIsNotAPropertyIsRefused()
    {
        using var session = database.OpenSession();

        _assertRefusedBeforeAnySql(() => session.Query<Order>().FetchMany(o => o.Lines.Where(l => l.Qty > 1)).AsSplitQuery(),
            "AsSplitQuery() requires fetch selectors that access a mapped property directly, such as o => o.Lines; found '*'.");
    }

    public static TheoryData<string, Func<ISession, IQueryable<Order>>> CollectionsFetchedAsReferences => new()
    {
        { "Order.Lines", s => s.Query<Order>().Fetch(o => o.Lines) },
        { "Shipment.Packages", s => s.Query<Order>().FetchMany(o => o.Shipments).ThenFetch(h => h.Packages) },
    };

    [Theory]
    [MemberData(nameof(CollectionsFetchedAsReferences))]
    public void CollectionFetchedAsAReferenceIsRefused(string property, Func<ISession, IQueryable<Order>> build)
    {
        // NHibernate joins such a collection into the root query, where paging would cut it.
        using var session = database.OpenSession();

        _assertRefusedBeforeAnySql(() => build(session).OrderBy(o => o.Id).Take(50).AsSplitQuery(),
            $"AsSplitQuery() fetches collections only with FetchMany or ThenFetchMany; '{property}' is a collection fetched with Fetch or ThenFetch.");
    }

    [Fact]
    public void FetchLazyPropertiesIsRefused()
    {
        using var session = database.OpenSession();

        _assertRefusedBeforeAnySql(() => session.Query<Order>().FetchLazyProperties().FetchMany(o => o.Lines).AsSplitQuery(),
            "AsSplitQuery() does not support the 'FetchLazyProperties' operator. Before AsSplitQuery() use only Where, OrderBy, OrderByDescending, ThenBy, ThenByDescending, Skip, Take, Distinct, Fetch, FetchMany, ThenFetch and ThenFetchMany.");
    }

    private void _assertRefusedBeforeAnySql(System.Action refuse, string expectedMessage)
    {
        var before = database.StatementCount;

        refuse.Should().Throw<NotSupportedException>().WithMessage(expectedMessage);
        (database.StatementCount - before).Should().Be(0);
    }
}
