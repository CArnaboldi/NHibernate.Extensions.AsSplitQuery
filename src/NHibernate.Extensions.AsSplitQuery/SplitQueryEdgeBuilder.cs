using System.Linq.Expressions;
using NHibernate.Linq;

namespace NHibernate.Extensions.AsSplitQuery;

/// <summary>
/// Builds the query that loads one fetched collection for a lot of roots: it starts from the roots, walks the
/// caller's own selectors down to the collection's owners, fetches the collection with NHibernate's
/// <c>FetchMany</c>, and brings along the references fetched under it.
/// </summary>
internal static class SplitQueryEdgeBuilder
{
    public static IQueryable Build(SplitQueryShape shape, FetchNode collection, IReadOnlyList<object> lot)
    {
        var roots = QueryableMethods.WhereIn(shape.Source, ((IQueryable)shape.Source.Value!).ElementType, lot);
        var owners = _ownersPath(roots, collection);
        if (collection.RequiresOwnerQuery)
        {
            // The path can reach the same owner more than once: the query starts from the owners themselves,
            // distinct by construction, and keeps the path as a subquery filter.
            var ownerSource = QueryableMethods.QuerySource(collection.OwnerType, (DefaultQueryProvider)shape.Provider);
            owners = QueryableMethods.WhereInSubquery(ownerSource, owners, collection.OwnerType);
        }
        return shape.Provider.CreateQuery(_fetchWithReferences(owners, collection));
    }

    /// <summary>The roots mapped to the owners of <paramref name="collection"/>: Select per reference, SelectMany per collection.</summary>
    private static Expression _ownersPath(Expression roots, FetchNode collection)
    {
        var ancestors = new List<FetchNode>();
        for (var node = collection.Parent; node != null; node = node.Parent) ancestors.Insert(0, node);

        var path = roots;
        foreach (var ancestor in ancestors)
            path = ancestor.IsCollection
                ? QueryableMethods.SelectMany(path, ancestor.Selector, ancestor.RelatedType)
                : QueryableMethods.Select(path, ancestor.Selector);
        return path;
    }

    /// <summary>
    /// <c>owners.FetchMany(c)</c>, repeated once per chain of references under the collection:
    /// <c>.FetchMany(c).ThenFetch(r1).ThenFetch(r2)</c>, so that no reference is left to a lazy load.
    /// </summary>
    private static Expression _fetchWithReferences(Expression owners, FetchNode collection)
    {
        var chains = new List<List<FetchNode>>();
        _collectReferenceChains(collection, new List<FetchNode>(), chains);
        if (chains.Count == 0) return QueryableMethods.FetchMany(owners, collection);

        var query = owners;
        foreach (var chain in chains)
        {
            query = QueryableMethods.FetchMany(query, collection);
            var fetched = collection;
            foreach (var reference in chain)
            {
                query = QueryableMethods.ThenFetch(query, collection.OwnerType, fetched.RelatedType, reference);
                fetched = reference;
            }
        }
        return query;
    }

    private static void _collectReferenceChains(FetchNode node, List<FetchNode> prefix, List<List<FetchNode>> chains)
    {
        var references = node.Children.Where(child => !child.IsCollection).ToList();
        if (references.Count == 0)
        {
            if (prefix.Count > 0) chains.Add(prefix);
            return;
        }
        foreach (var reference in references)
            _collectReferenceChains(reference, new List<FetchNode>(prefix) { reference }, chains);
    }
}
