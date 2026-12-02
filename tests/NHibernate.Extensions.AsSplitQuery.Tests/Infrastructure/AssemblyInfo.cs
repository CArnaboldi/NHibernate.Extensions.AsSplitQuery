using Xunit;

// Every test shares one seeded database and counts statements on the session factory's statistics, which are
// global to the factory: the count is right only while one test runs at a time.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
