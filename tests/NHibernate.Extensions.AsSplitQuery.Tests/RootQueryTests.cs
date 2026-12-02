using FluentAssertions;
using NHibernate.Extensions.AsSplitQuery.Tests.Infrastructure;
using NHibernate.Linq;

namespace NHibernate.Extensions.AsSplitQuery.Tests;

/// <summary>The roots of a split query are those of the plain query: same filter, order and page.</summary>
[Collection(DatabaseCollection.Name)]
public class RootQueryTests(TestDatabase database)
{
    [Fact]
    public void RootsKeepTheOrderAndPageOfThePlainQuery()
    {
        var statements = GraphOracle.AssertSplitMatchesLazyLoad(database,
            s => _page(s.Query<Order>()),
            s => _page(s.Query<Order>().Fetch(o => o.Customer)).AsSplitQuery().ToList(),
            "Customer");

        statements.Should().Be(1, "reference fetches stay in the root query");
    }

    [Fact]
    public void EmptyPageRunsOneTrip()
    {
        using var session = database.OpenSession();
        var before = database.StatementCount;

        var roots = session.Query<Order>().FetchMany(o => o.Lines).OrderBy(o => o.Id).Skip(TestData.Orders).Take(10)
            .AsSplitQuery().ToList();

        roots.Should().BeEmpty();
        (database.StatementCount - before).Should().Be(1);
    }

    private static IQueryable<Order> _page(IQueryable<Order> query)
        => query.Where(o => o.Code.StartsWith("ORD")).OrderByDescending(o => o.OrderDate).ThenBy(o => o.Id).Skip(10).Take(20);
}
