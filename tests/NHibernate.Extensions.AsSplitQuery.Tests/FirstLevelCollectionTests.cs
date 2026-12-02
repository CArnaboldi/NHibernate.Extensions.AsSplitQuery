using FluentAssertions;
using NHibernate.Extensions.AsSplitQuery.Tests.Infrastructure;
using NHibernate.Linq;

namespace NHibernate.Extensions.AsSplitQuery.Tests;

/// <summary>Collections of the roots, of every kind, each loaded by a query of its own in one trip after the roots.</summary>
[Collection(DatabaseCollection.Name)]
public class FirstLevelCollectionTests(TestDatabase database)
{
    [Fact]
    public void SetIsLoaded() => _assertPageMatchesLazyLoad(q => q.FetchMany(o => o.Lines), "Lines");

    [Fact]
    public void BagIsLoaded() => _assertPageMatchesLazyLoad(q => q.FetchMany(o => o.Notes), "Notes");

    [Fact]
    public void ListIsLoaded() => _assertPageMatchesLazyLoad(q => q.FetchMany(o => o.Steps), "Steps");

    [Fact]
    public void ManyToManyIsLoaded() => _assertPageMatchesLazyLoad(q => q.FetchMany(o => o.Tags), "Tags");

    [Fact]
    public void SiblingCollectionsTakeOneQueryEachInOneTrip()
    {
        var statements = _assertPageMatchesLazyLoad(
            q => q.FetchMany(o => o.Lines).FetchMany(o => o.Notes).FetchMany(o => o.Steps).FetchMany(o => o.Tags),
            "Lines", "Notes", "Steps", "Tags");

        statements.Should().Be(2, "the roots take one trip and the four collection queries share the second");
    }

    [Fact]
    public void ReferenceUnderCollectionComesWithIt()
    {
        var statements = _assertPageMatchesLazyLoad(q => q.FetchMany(o => o.Lines).ThenFetch(l => l.Product), "Lines.Product");

        statements.Should().Be(2, "the products come with their lines, not one query per line");
    }

    [Fact]
    public void FilterOnTheCollectionDoesNotTrimIt()
    {
        GraphOracle.AssertSplitMatchesLazyLoad(database,
            s => s.Query<Order>().Where(o => o.Lines.Any(l => l.Qty > 7)).OrderBy(o => o.Id).Take(50),
            s => s.Query<Order>().Where(o => o.Lines.Any(l => l.Qty > 7)).FetchMany(o => o.Lines).OrderBy(o => o.Id).Take(50)
                .AsSplitQuery().ToList(),
            "Lines");
    }

    private long _assertPageMatchesLazyLoad(Func<IQueryable<Order>, IQueryable<Order>> fetch, params string[] paths)
        => GraphOracle.AssertSplitMatchesLazyLoad(database,
            s => _page(s.Query<Order>()),
            s => _page(fetch(s.Query<Order>())).AsSplitQuery().ToList(),
            paths);

    private static IQueryable<Order> _page(IQueryable<Order> query) => query.OrderBy(o => o.Id).Skip(100).Take(50);
}
