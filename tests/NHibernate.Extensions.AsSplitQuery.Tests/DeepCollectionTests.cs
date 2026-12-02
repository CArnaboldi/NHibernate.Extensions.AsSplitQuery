using System.Linq.Expressions;
using FluentAssertions;
using NHibernate.Extensions.AsSplitQuery.Tests.Infrastructure;
using NHibernate.Linq;

namespace NHibernate.Extensions.AsSplitQuery.Tests;

/// <summary>
/// Collections below the roots, including the shapes where a single fetch chain duplicates bag elements: a bag in the
/// middle of a chain, and a bag whose owner is shared by several roots.
/// </summary>
[Collection(DatabaseCollection.Name)]
public class DeepCollectionTests(TestDatabase database)
{
    [Fact]
    public void NestedSetThenBag()
    {
        var statements = _assertPageMatchesLazyLoad(
            q => q.FetchMany(o => o.Lines).ThenFetchMany(l => l.Components).ThenFetchMany(c => c.Parts),
            "Lines.Components.Parts");

        statements.Should().Be(2);
    }

    [Fact]
    public void BagInTheMiddleOfAChain()
        => _assertPageMatchesLazyLoad(q => q.FetchMany(o => o.Shipments).ThenFetchMany(s => s.Packages), "Shipments.Packages");

    [Fact]
    public void BagUnderASharedOwner()
    {
        // In the first hundred orders every customer has two roots, and every seventh order has no customer.
        GraphOracle.AssertSplitMatchesLazyLoad(database,
            s => s.Query<Order>().OrderBy(o => o.Id).Take(100),
            s => s.Query<Order>().Fetch(o => o.Customer).ThenFetchMany(c => c.Contacts).OrderBy(o => o.Id).Take(100)
                .AsSplitQuery().ToList(),
            "Customer.Contacts");
    }

    [Fact]
    public void SiblingBranchesUnderOneCollection()
    {
        var statements = _assertPageMatchesLazyLoad(
            q => q.FetchMany(o => o.Lines).ThenFetchMany(l => l.Components)
                .FetchMany(o => o.Lines).ThenFetchMany(l => l.Discounts)
                .FetchMany(o => o.Lines).ThenFetch(l => l.Product),
            "Lines.Components", "Lines.Discounts", "Lines.Product");

        statements.Should().Be(2);
    }

    [Fact]
    public void CompositeKeyRoot()
    {
        GraphOracle.AssertSplitMatchesLazyLoad(database,
            s => s.Query<Pair>().OrderBy(p => p.A).Skip(2).Take(5),
            s => s.Query<Pair>().FetchMany(p => p.Items).OrderBy(p => p.A).Skip(2).Take(5).AsSplitQuery().ToList(),
            "Items");
    }

    [Fact]
    public void SelfReferencingSetsAtEveryLevel()
    {
        // Every level of the tree is the root type again: a fetch along the path would attach to the roots.
        GraphOracle.AssertSplitMatchesLazyLoad(database,
            s => s.Query<Category>().Where(c => c.Parent == null).OrderBy(c => c.Id),
            s => s.Query<Category>().FetchMany(c => c.Children).ThenFetchMany(c => c.Children).ThenFetchMany(c => c.Children)
                .Where(c => c.Parent == null).OrderBy(c => c.Id).AsSplitQuery().ToList(),
            "Children.Children.Children");
    }

    [Fact]
    public void SetDeclaredOnABaseClassSharedWithTheRoots()
    {
        GraphOracle.AssertSplitMatchesLazyLoad(database,
            s => s.Query<Binder>().OrderBy(b => b.Id),
            s => s.Query<Binder>().FetchMany(b => b.Attachments).FetchMany(b => b.Sheets).ThenFetchMany(h => h.Attachments)
                .OrderBy(b => b.Id).AsSplitQuery().ToList(),
            "Attachments", "Sheets.Attachments");
    }

    [Fact]
    public void OtherLinqProviderIsRefused()
    {
        // The collection queries are futures and their owners need a query source on the session: both come from
        // NHibernate's default provider, also for a collection of the roots.
        using var session = database.OpenSession();
        var plain = session.Query<Order>();
        var custom = new NhQueryable<Order>(new ForwardingQueryProvider(plain.Provider), plain.Expression);
        var before = database.StatementCount;

        var refuse = () => custom.FetchMany(o => o.Lines).AsSplitQuery();

        refuse.Should().Throw<NotSupportedException>().WithMessage(
            $"AsSplitQuery() requires NHibernate's default LINQ provider; this query uses '{typeof(ForwardingQueryProvider).FullName}'.");
        (database.StatementCount - before).Should().Be(0);
    }

    private long _assertPageMatchesLazyLoad(Func<IQueryable<Order>, IQueryable<Order>> fetch, params string[] paths)
        => GraphOracle.AssertSplitMatchesLazyLoad(database,
            s => _page(s.Query<Order>()),
            s => _page(fetch(s.Query<Order>())).AsSplitQuery().ToList(),
            paths);

    private static IQueryable<Order> _page(IQueryable<Order> query) => query.OrderBy(o => o.Id).Skip(200).Take(50);

    /// <summary>A LINQ provider of the caller's own that forwards to NHibernate's.</summary>
    private sealed class ForwardingQueryProvider(IQueryProvider inner) : IQueryProvider
    {
        public IQueryable CreateQuery(Expression expression) => throw new NotSupportedException();

        public IQueryable<TElement> CreateQuery<TElement>(Expression expression) => new NhQueryable<TElement>(this, expression);

        public object? Execute(Expression expression) => inner.Execute(expression);

        public TResult Execute<TResult>(Expression expression) => inner.Execute<TResult>(expression);
    }
}
