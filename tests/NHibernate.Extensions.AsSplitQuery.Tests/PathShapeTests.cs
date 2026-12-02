using NHibernate.Extensions.AsSplitQuery.Tests.Infrastructure;
using NHibernate.Linq;

namespace NHibernate.Extensions.AsSplitQuery.Tests;

/// <summary>
/// The paths from the roots to a collection below them: through references and many-to-many sets, back to an
/// entity type already on the path, to every collection kind, and to the same collection by two paths.
/// </summary>
[Collection(DatabaseCollection.Name)]
public class PathShapeTests(TestDatabase database)
{
    [Fact]
    public void SetsUnderAReference()
        => _assertOrdersMatchLazyLoad(q => q.Fetch(o => o.Customer).ThenFetchMany(c => c.Interests).ThenFetchMany(t => t.Aliases),
            "Customer.Interests.Aliases");

    [Fact]
    public void SetUnderASharedManyToMany()
        => _assertOrdersMatchLazyLoad(q => q.FetchMany(o => o.Tags).ThenFetchMany(t => t.Aliases), "Tags.Aliases");

    [Fact]
    public void CollectionsUnderAReferenceUnderACollection()
        => _assertOrdersMatchLazyLoad(q => q.FetchMany(o => o.Lines).ThenFetch(l => l.Product).ThenFetchMany(p => p.Tags).ThenFetchMany(t => t.Aliases),
            "Lines.Product.Tags.Aliases");

    [Fact]
    public void TwoReferenceChainsUnderOneCollection()
        => _assertOrdersMatchLazyLoad(
            q => q.FetchMany(o => o.Lines).ThenFetch(l => l.Product)
                .FetchMany(o => o.Lines).ThenFetch(l => l.Order).ThenFetch(o => o.Customer),
            "Lines.Product", "Lines.Order.Customer");

    [Fact]
    public void SameCollectionReachedByTwoPaths()
    {
        // The customers of the orders' shipments are the orders' own customers: both paths load the same bags.
        _assertOrdersMatchLazyLoad(
            q => q.Fetch(o => o.Customer).ThenFetchMany(c => c.Contacts)
                .FetchMany(o => o.Shipments).ThenFetch(h => h.Order).ThenFetch(o => o.Customer).ThenFetchMany(c => c.Contacts),
            "Customer.Contacts", "Shipments.Order.Customer.Contacts");
    }

    [Fact]
    public void EveryCollectionKindUnderASharedReference()
    {
        // Several lines share each order: every kind of collection of the order is reached once per line.
        GraphOracle.AssertSplitMatchesLazyLoad(database,
            s => s.Query<OrderLine>().OrderBy(l => l.Id).Take(200),
            s => s.Query<OrderLine>()
                .Fetch(l => l.Order).ThenFetchMany(o => o.Steps)
                .Fetch(l => l.Order).ThenFetchMany(o => o.Watchers)
                .Fetch(l => l.Order).ThenFetchMany(o => o.Labels)
                .Fetch(l => l.Order).ThenFetchMany(o => o.Attributes)
                .Fetch(l => l.Order).ThenFetchMany(o => o.Tags)
                .OrderBy(l => l.Id).Take(200).AsSplitQuery().ToList(),
            "Order.Steps", "Order.Watchers", "Order.Labels", "Order.Attributes", "Order.Tags");
    }

    [Fact]
    public void SelfReferencingBagsAtEveryLevel()
    {
        GraphOracle.AssertSplitMatchesLazyLoad(database,
            s => s.Query<Category>().Where(c => c.Parent == null).OrderBy(c => c.Id),
            s => s.Query<Category>().FetchMany(c => c.ChildrenBag).ThenFetchMany(c => c.ChildrenBag).ThenFetchMany(c => c.ChildrenBag)
                .Where(c => c.Parent == null).OrderBy(c => c.Id).AsSplitQuery().ToList(),
            "ChildrenBag.ChildrenBag.ChildrenBag");
    }

    [Fact]
    public void CompositeKeyOwnerUnderAReference()
    {
        GraphOracle.AssertSplitMatchesLazyLoad(database,
            s => s.Query<PairHolder>().OrderBy(h => h.Id),
            s => s.Query<PairHolder>().Fetch(h => h.Pair).ThenFetchMany(p => p.Items).OrderBy(h => h.Id).AsSplitQuery().ToList(),
            "Pair.Items");
    }

    private void _assertOrdersMatchLazyLoad(Func<IQueryable<Order>, IQueryable<Order>> fetch, params string[] paths)
        => GraphOracle.AssertSplitMatchesLazyLoad(database,
            s => _page(s.Query<Order>()),
            s => _page(fetch(s.Query<Order>())).AsSplitQuery().ToList(),
            paths);

    // The first hundred orders share customers, tags and products.
    private static IQueryable<Order> _page(IQueryable<Order> query) => query.OrderBy(o => o.Id).Take(100);
}
