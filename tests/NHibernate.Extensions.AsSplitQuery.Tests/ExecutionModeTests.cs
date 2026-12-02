using FluentAssertions;
using NHibernate.Extensions.AsSplitQuery.Tests.Infrastructure;
using NHibernate.Linq;

namespace NHibernate.Extensions.AsSplitQuery.Tests;

/// <summary>Large pages, the single-result methods, async execution, futures and query options.</summary>
[Collection(DatabaseCollection.Name)]
public class ExecutionModeTests(TestDatabase database)
{
    [Fact]
    public void LargePageIsSplitIntoLots()
    {
        // Three collection queries take 3 × 666 parameters per trip at most: 1.500 roots need three lots.
        var statements = GraphOracle.AssertSplitMatchesLazyLoad(database,
            s => s.Query<Order>().OrderBy(o => o.Id).Take(1500),
            s => s.Query<Order>().FetchMany(o => o.Lines).FetchMany(o => o.Notes).FetchMany(o => o.Tags).OrderBy(o => o.Id).Take(1500)
                .AsSplitQuery().ToList(),
            "Lines", "Notes", "Tags");

        statements.Should().Be(4);
    }

    [Fact]
    public void FirstLoadsOneRootWithItsCollections()
    {
        GraphOracle.AssertSplitMatchesLazyLoad(database,
            s => s.Query<Order>().OrderBy(o => o.Id).Skip(40).Take(1),
            s => new[] { s.Query<Order>().FetchMany(o => o.Lines).OrderBy(o => o.Id).Skip(40).AsSplitQuery().First() },
            "Lines");
    }

    [Fact]
    public void SingleLoadsTheOnlyRootWithItsCollections()
    {
        GraphOracle.AssertSplitMatchesLazyLoad(database,
            s => s.Query<Order>().Where(o => o.Id == 42),
            s => new[] { s.Query<Order>().FetchMany(o => o.Lines).Where(o => o.Id == 42).AsSplitQuery().Single() },
            "Lines");
    }

    [Fact]
    public void SingleKeepsTheTakeOfTheCaller()
    {
        // The latest order: NHibernate keeps only the last Take of a query, so the caller's Take(1) must stay the last.
        GraphOracle.AssertSplitMatchesLazyLoad(database,
            s => s.Query<Order>().OrderByDescending(o => o.Id).Take(1),
            s => new[] { s.Query<Order>().FetchMany(o => o.Lines).OrderByDescending(o => o.Id).Take(1).AsSplitQuery().Single() },
            "Lines");
    }

    public static TheoryData<string> SingleResultMethods => new() { "First", "FirstOrDefault", "Single", "SingleOrDefault" };

    [Theory]
    [MemberData(nameof(SingleResultMethods))]
    public void EmptyResultFollowsLinq(string method)
    {
        using var session = database.OpenSession();
        var query = session.Query<Order>().FetchMany(o => o.Lines).Where(o => o.Id < 0).AsSplitQuery();
        var before = database.StatementCount;

        var run = () => _single(query, method);

        if (method.EndsWith("OrDefault")) run().Should().BeNull();
        else run.Should().Throw<InvalidOperationException>();
        (database.StatementCount - before).Should().Be(1);
    }

    [Fact]
    public void SingleOnSeveralRootsThrowsBeforeLoadingCollections()
    {
        using var session = database.OpenSession();
        var query = session.Query<Order>().FetchMany(o => o.Lines).Where(o => o.Id < 10).AsSplitQuery();
        var before = database.StatementCount;

        query.Invoking(q => q.Single()).Should().Throw<InvalidOperationException>();
        (database.StatementCount - before).Should().Be(1);
    }

    [Fact]
    public async Task ToListAsyncLoadsTheGraph()
    {
        var statements = await GraphOracle.AssertSplitMatchesLazyLoadAsync(database,
            s => _page(s.Query<Order>()),
            async s => await _page(s.Query<Order>().FetchMany(o => o.Lines).ThenFetchMany(l => l.Discounts)).AsSplitQuery().ToListAsync(),
            null, "Lines.Discounts");

        statements.Should().Be(2);
    }

    [Theory]
    [MemberData(nameof(SingleResultMethods))]
    public async Task SingleResultAsyncLoadsTheGraph(string method)
    {
        await GraphOracle.AssertSplitMatchesLazyLoadAsync(database,
            s => s.Query<Order>().Where(o => o.Id == 42),
            async s => new[] { (await _singleAsync(s.Query<Order>().FetchMany(o => o.Lines).Where(o => o.Id == 42).AsSplitQuery(), method))! },
            null, "Lines");
    }

    [Fact]
    public void FutureSharesTheTripWithOtherFutures()
    {
        long total = 0;
        var statements = GraphOracle.AssertSplitMatchesLazyLoad(database,
            s => _page(s.Query<Order>()),
            s =>
            {
                var count = s.Query<Order>().ToFutureValue(q => q.LongCount());
                var page = _page(s.Query<Order>().FetchMany(o => o.Lines).FetchMany(o => o.Notes)).AsSplitQuery().ToFuture();
                var roots = page.GetEnumerable().ToList();
                total = count.Value;
                return roots;
            },
            "Lines", "Notes");

        statements.Should().Be(2, "count and roots share the first trip, the collections take the second");
        total.Should().Be(TestData.Orders);
    }

    [Fact]
    public async Task FutureReadsAsynchronously()
    {
        var statements = await GraphOracle.AssertSplitMatchesLazyLoadAsync(database,
            s => _page(s.Query<Order>()),
            async s => (await _page(s.Query<Order>().FetchMany(o => o.Lines)).AsSplitQuery().ToFuture().GetEnumerableAsync()).ToList(),
            null, "Lines");

        statements.Should().Be(2);
    }

    [Fact]
    public void WithOptionsReachesTheCollectionQueries()
    {
        using var session = database.OpenSession();

        var roots = _page(session.Query<Order>().WithOptions(o => o.SetReadOnly(true)).FetchMany(o => o.Lines)).AsSplitQuery().ToList();

        roots.Should().OnlyContain(o => session.IsReadOnly(o));
        roots.SelectMany(o => o.Lines).Should().NotBeEmpty().And.OnlyContain(l => session.IsReadOnly(l));
    }

    private static Order? _single(SplitQuery<Order> query, string method) => method switch
    {
        "First" => query.First(),
        "FirstOrDefault" => query.FirstOrDefault(),
        "Single" => query.Single(),
        _ => query.SingleOrDefault(),
    };

    private static async Task<Order?> _singleAsync(SplitQuery<Order> query, string method) => method switch
    {
        "First" => await query.FirstAsync(),
        "FirstOrDefault" => await query.FirstOrDefaultAsync(),
        "Single" => await query.SingleAsync(),
        _ => await query.SingleOrDefaultAsync(),
    };

    private static IQueryable<Order> _page(IQueryable<Order> query) => query.OrderBy(o => o.Id).Skip(300).Take(50);
}
