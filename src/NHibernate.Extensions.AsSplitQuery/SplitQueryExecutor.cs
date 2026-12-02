namespace NHibernate.Extensions.AsSplitQuery;

/// <summary>
/// Loads the fetched collections of roots already loaded: one query per collection, all of a lot sent together as
/// futures in a single round trip.
/// </summary>
internal static class SplitQueryExecutor
{
    public static void LoadCollections(SplitQueryShape shape, IReadOnlyList<object> roots)
    {
        if (shape.Collections.Count == 0 || roots.Count == 0) return;

        var futures = shape.Collections.Select(c => QueryableMethods.ToFuture(SplitQueryEdgeBuilder.Build(shape, c, roots))).ToList();
        foreach (var future in futures) future.Load();
    }
}
