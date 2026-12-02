using System.Linq.Expressions;

namespace NHibernate.Extensions.AsSplitQuery;

/// <summary>
/// Builds the query that loads one fetched collection for a lot of roots: it starts from the roots, fetches the
/// collection with NHibernate's own <c>FetchMany</c>, and brings along the references fetched under it.
/// </summary>
internal static class SplitQueryEdgeBuilder
{
    public static IQueryable Build(SplitQueryShape shape, FetchNode collection, IReadOnlyList<object> lot)
    {
        var roots = QueryableMethods.WhereIn(shape.Source, ((IQueryable)shape.Source.Value!).ElementType, lot);
        return shape.Provider.CreateQuery(_fetchWithReferences(roots, collection));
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
