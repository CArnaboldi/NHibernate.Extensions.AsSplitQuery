namespace NHibernate.Extensions.AsSplitQuery;

/// <summary>
/// Loads the fetched collections of roots already loaded: one query per collection, all of a lot of roots sent
/// together as futures in a single round trip.
/// </summary>
internal static class SplitQueryExecutor
{
    // At most 1.000 values in one IN list (Oracle's limit) and 2.000 parameters in one command: SQL Server refuses
    // more than 2.100, also when they are spread over the queries of one batch.
    private const int MaxRootsPerLot = 1000;
    private const int MaxParametersPerTrip = 2000;

    public static void LoadCollections(SplitQueryShape shape, IReadOnlyList<object> roots)
    {
        foreach (var lot in _lots(shape, roots))
            foreach (var future in _registerCollectionQueries(shape, lot))
                future.Load();
    }

    public static async Task LoadCollectionsAsync(SplitQueryShape shape, IReadOnlyList<object> roots, CancellationToken cancellationToken)
    {
        foreach (var lot in _lots(shape, roots))
            foreach (var future in _registerCollectionQueries(shape, lot))
                await future.LoadAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Each collection query of a lot sends one parameter per root.</summary>
    public static int LotSize(int collectionCount) => Math.Max(1, Math.Min(MaxRootsPerLot, MaxParametersPerTrip / collectionCount));

    private static IEnumerable<object[]> _lots(SplitQueryShape shape, IReadOnlyList<object> roots)
        => shape.Collections.Count == 0 ? Enumerable.Empty<object[]>() : roots.Chunk(LotSize(shape.Collections.Count));

    // All futures are registered before the first is read: reading one sends the whole batch in one trip.
    private static List<IFutureLoad> _registerCollectionQueries(SplitQueryShape shape, IReadOnlyList<object> lot)
        => shape.Collections.Select(c => QueryableMethods.ToFuture(SplitQueryEdgeBuilder.Build(shape, c, lot))).ToList();
}
