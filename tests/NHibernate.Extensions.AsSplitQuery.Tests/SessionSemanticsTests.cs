using FluentAssertions;
using NHibernate.Extensions.AsSplitQuery.Tests.Infrastructure;
using NHibernate.Linq;

namespace NHibernate.Extensions.AsSplitQuery.Tests;

/// <summary>
/// A split query leaves the session as NHibernate's own loading would: nothing to flush, unsaved changes kept,
/// later changes written normally, class filters honoured; and it loads the collection kinds without an entity
/// on the other side (value bags, idbags, maps).
/// </summary>
[Collection(DatabaseCollection.Name)]
public class SessionSemanticsTests(TestDatabase database)
{
    [Fact]
    public void FlushAfterLoadWritesNothing()
    {
        using var session = database.OpenSession();
        _page(session.Query<Order>()
                .FetchMany(o => o.Lines).ThenFetchMany(l => l.Components).ThenFetchMany(c => c.Parts)
                .FetchMany(o => o.Tags).FetchMany(o => o.Steps).FetchMany(o => o.Labels).FetchMany(o => o.Watchers)
                .FetchMany(o => o.Attributes).Fetch(o => o.Customer).ThenFetchMany(c => c.Contacts))
            .AsSplitQuery().ToList();
        var before = database.StatementCount;

        session.IsDirty().Should().BeFalse();
        session.Flush();

        (database.StatementCount - before).Should().Be(0);
    }

    [Fact]
    public void InitializedDirtyCollectionIsLeftAlone()
    {
        using var session = database.OpenSession();
        session.FlushMode = FlushMode.Manual;
        var order = session.Get<Order>(310);
        var unsaved = new OrderNote { Id = 900_001, Text = "unsaved", Order = order };
        order.Notes.Add(unsaved);
        var notesBefore = order.Notes.ToList();

        _page(session.Query<Order>().FetchMany(o => o.Notes)).AsSplitQuery().ToList();

        order.Notes.Should().Equal(notesBefore);
    }

    [Fact]
    public void ChangesAfterLoadAreWrittenAsAfterALazyLoad()
    {
        var afterSplit = _flushStatementsAfterAChange(s => _page(s.Query<Order>().FetchMany(o => o.Notes)).AsSplitQuery().ToList());
        var afterLazyLoad = _flushStatementsAfterAChange(s => _page(s.Query<Order>()).ToList());

        afterSplit.Should().Be(afterLazyLoad);
    }

    /// <summary>Changes one note and adds another, flushes, rolls back: the statements of the flush.</summary>
    private long _flushStatementsAfterAChange(Func<ISession, List<Order>> load)
    {
        using var session = database.OpenSession();
        using var transaction = session.BeginTransaction();
        var order = load(session).First(o => o.Notes.Count > 0);
        order.Notes[0].Text = "changed";
        order.Notes.Add(new OrderNote { Id = 900_002, Text = "added", Order = order });
        var before = database.StatementCount;

        session.Flush();

        var statements = database.StatementCount - before;
        transaction.Rollback();
        return statements;
    }

    [Fact]
    public void ProxyRootsAlreadyInSession()
    {
        GraphOracle.AssertSplitMatchesLazyLoad(database,
            s => _page(s.Query<Order>()),
            s =>
            {
                foreach (var id in new[] { 301, 305, 349 }) s.Load<Order>(id);
                return _page(s.Query<Order>().FetchMany(o => o.Lines).ThenFetchMany(l => l.Discounts)).AsSplitQuery().ToList();
            },
            "Lines.Discounts");
    }

    [Fact]
    public void TenantFilterMatchesLazyLoad()
    {
        // The first 150 orders include orders of tenant 2 (hidden) and orders whose lines alternate tenants.
        GraphOracle.AssertSplitMatchesLazyLoad(database,
            s => s.Query<Order>().OrderBy(o => o.Id).Take(150),
            s => s.Query<Order>().FetchMany(o => o.Lines).FetchMany(o => o.Notes).OrderBy(o => o.Id).Take(150)
                .AsSplitQuery().ToList(),
            tenant: 1, "Lines", "Notes");
    }

    [Fact]
    public void OwnerHiddenByItsClassFilterLeavesItsCollectionsToLazyLoading()
    {
        // A collection is not filtered by its elements' class filter, so the lines of tenant 2 are in the graph of
        // an order of tenant 1; a query on the lines, which loads their components, does not return them.
        using var splitSession = database.OpenSession(tenant: 1);
        var orders = splitSession.Query<Order>().FetchMany(o => o.Lines).ThenFetchMany(l => l.Components)
            .OrderBy(o => o.Id).Take(150).AsSplitQuery().ToList();

        var lines = orders.SelectMany(o => o.Lines).ToList();
        var lazyLines = lines.Where(l => !NHibernateUtil.IsInitialized(l.Components)).Select(l => l.Id);
        lazyLines.Should().NotBeEmpty().And.BeEquivalentTo(lines.Where(l => l.TenantId != 1).Select(l => l.Id));

        using var lazySession = database.OpenSession(tenant: 1);
        var expected = lazySession.Query<Order>().OrderBy(o => o.Id).Take(150).ToList();
        GraphOracle.Signatures(splitSession, orders, strict: false, "Lines.Components")
            .Should().Equal(GraphOracle.Signatures(lazySession, expected, strict: false, "Lines.Components"));
    }

    [Fact]
    public void ElementBagIsLoaded() => _assertPageMatchesLazyLoad(q => q.FetchMany(o => o.Labels), "Labels");

    [Fact]
    public void IdBagIsLoaded() => _assertPageMatchesLazyLoad(q => q.FetchMany(o => o.Watchers), "Watchers");

    [Fact]
    public void ElementMapIsLoaded() => _assertPageMatchesLazyLoad(q => q.FetchMany(o => o.Attributes), "Attributes");

    private void _assertPageMatchesLazyLoad(Func<IQueryable<Order>, IQueryable<Order>> fetch, string path)
        => GraphOracle.AssertSplitMatchesLazyLoad(database,
            s => _page(s.Query<Order>()),
            s => _page(fetch(s.Query<Order>())).AsSplitQuery().ToList(),
            path);

    private static IQueryable<Order> _page(IQueryable<Order> query) => query.OrderBy(o => o.Id).Skip(300).Take(50);
}
