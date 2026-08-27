using Xunit;

// AsSplitQueryOptions is process-wide state that the batching tests change, and the test
// connection provider hands every session the same in-memory database. Both make sense only
// while one test runs at a time.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
