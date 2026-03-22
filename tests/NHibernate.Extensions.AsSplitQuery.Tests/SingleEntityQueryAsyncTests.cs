namespace NHibernate.Extensions.AsSplitQuery.Tests;

using FluentAssertions;
using NHibernate.Extensions.AsSplitQuery;
using NHibernate.Linq;
using Xunit;

/// <summary>
/// Tests for AsSplitQuery with async single entity query methods (FirstAsync, SingleAsync, etc.).
/// </summary>
public class SingleEntityQueryAsyncTests : SplitQueryTestBase
{
    /// <summary>
    /// Tests that AsSplitQuery works correctly with FirstAsync() and loads nested collections.
    /// </summary>
    [Fact]
    public async Task AsSplitQuery_WithFirstAsync_ShouldLoadNestedCollections()
    {
        // Arrange
        using (var session = _sessionFactory.OpenSession())
        using (var transaction = session.BeginTransaction())
        {
            var order = new TestOrder { Code = "ORD001" };
            var phase1 = new TestPhase { Name = "Phase1", Order = order };
            var phase2 = new TestPhase { Name = "Phase2", Order = order };
            var downtime1 = new TestDowntime { Reason = "Breakdown", Phase = phase1 };
            var downtime2 = new TestDowntime { Reason = "Maintenance", Phase = phase2 };

            phase1.Downtimes.Add(downtime1);
            phase2.Downtimes.Add(downtime2);
            order.Phases.Add(phase1);
            order.Phases.Add(phase2);

            await session.SaveAsync(order);
            await transaction.CommitAsync();
        }

        // Act
        using (var session = _sessionFactory.OpenSession())
        {
            var result = await session.Query<TestOrder>()
                .FetchMany(o => o.Phases)
                .ThenFetchMany(p => p.Downtimes)
                .AsSplitQuery()
                .FirstAsync();

            // Assert
            result.Should().NotBeNull();
            result.Code.Should().Be("ORD001");
            result.Phases.Should().HaveCount(2);
            result.Phases.SelectMany(p => p.Downtimes).Should().HaveCount(2);
        }
    }

    /// <summary>
    /// Tests that AsSplitQuery works correctly with FirstOrDefaultAsync() and loads nested collections.
    /// </summary>
    [Fact]
    public async Task AsSplitQuery_WithFirstOrDefaultAsync_ShouldLoadNestedCollections()
    {
        // Arrange
        using (var session = _sessionFactory.OpenSession())
        using (var transaction = session.BeginTransaction())
        {
            var order = new TestOrder { Code = "ORD001" };
            var phase = new TestPhase { Name = "Phase1", Order = order };
            var downtime = new TestDowntime { Reason = "Breakdown", Phase = phase };

            phase.Downtimes.Add(downtime);
            order.Phases.Add(phase);

            await session.SaveAsync(order);
            await transaction.CommitAsync();
        }

        // Act
        using (var session = _sessionFactory.OpenSession())
        {
            var result = await session.Query<TestOrder>()
                .Where(o => o.Code == "ORD001")
                .FetchMany(o => o.Phases)
                .ThenFetchMany(p => p.Downtimes)
                .AsSplitQuery()
                .FirstOrDefaultAsync();

            // Assert
            result.Should().NotBeNull();
            result!.Phases.Should().HaveCount(1);
            result.Phases.First().Downtimes.Should().HaveCount(1);
        }
    }

    /// <summary>
    /// Tests that AsSplitQuery with FirstOrDefaultAsync() returns null when no results found.
    /// </summary>
    [Fact]
    public async Task AsSplitQuery_WithFirstOrDefaultAsync_ShouldReturnNull_WhenNoResults()
    {
        // Act
        using (var session = _sessionFactory.OpenSession())
        {
            var result = await session.Query<TestOrder>()
                .Where(o => o.Code == "NONEXISTENT")
                .FetchMany(o => o.Phases)
                .AsSplitQuery()
                .FirstOrDefaultAsync();

            // Assert
            result.Should().BeNull();
        }
    }

    /// <summary>
    /// Tests that AsSplitQuery works correctly with SingleAsync() and loads nested collections.
    /// </summary>
    [Fact]
    public async Task AsSplitQuery_WithSingleAsync_ShouldLoadNestedCollections()
    {
        // Arrange
        using (var session = _sessionFactory.OpenSession())
        using (var transaction = session.BeginTransaction())
        {
            var order = new TestOrder { Code = "ORD001" };
            var phase1 = new TestPhase { Name = "Phase1", Order = order };
            var phase2 = new TestPhase { Name = "Phase2", Order = order };

            order.Phases.Add(phase1);
            order.Phases.Add(phase2);

            await session.SaveAsync(order);
            await transaction.CommitAsync();
        }

        // Act
        using (var session = _sessionFactory.OpenSession())
        {
            var result = await session.Query<TestOrder>()
                .Where(o => o.Code == "ORD001")
                .FetchMany(o => o.Phases)
                .AsSplitQuery()
                .SingleAsync();

            // Assert
            result.Should().NotBeNull();
            result.Phases.Should().HaveCount(2);
        }
    }

    /// <summary>
    /// Tests that AsSplitQuery works correctly with SingleOrDefaultAsync() and loads nested collections.
    /// </summary>
    [Fact]
    public async Task AsSplitQuery_WithSingleOrDefaultAsync_ShouldLoadNestedCollections()
    {
        // Arrange
        using (var session = _sessionFactory.OpenSession())
        using (var transaction = session.BeginTransaction())
        {
            var order = new TestOrder { Code = "ORD001" };
            var phase = new TestPhase { Name = "Phase1", Order = order };
            var downtime = new TestDowntime { Reason = "Breakdown", Phase = phase };

            phase.Downtimes.Add(downtime);
            order.Phases.Add(phase);

            await session.SaveAsync(order);
            await transaction.CommitAsync();
        }

        // Act
        using (var session = _sessionFactory.OpenSession())
        {
            var result = await session.Query<TestOrder>()
                .Where(o => o.Code == "ORD001")
                .FetchMany(o => o.Phases)
                .ThenFetchMany(p => p.Downtimes)
                .AsSplitQuery()
                .SingleOrDefaultAsync();

            // Assert
            result.Should().NotBeNull();
            result!.Phases.Should().HaveCount(1);
            result.Phases.First().Downtimes.Should().HaveCount(1);
        }
    }

    /// <summary>
    /// Tests that AsSplitQuery with SingleOrDefaultAsync() returns null when no results found.
    /// </summary>
    [Fact]
    public async Task AsSplitQuery_WithSingleOrDefaultAsync_ShouldReturnNull_WhenNoResults()
    {
        // Act
        using (var session = _sessionFactory.OpenSession())
        {
            var result = await session.Query<TestOrder>()
                .Where(o => o.Code == "NONEXISTENT")
                .FetchMany(o => o.Phases)
                .AsSplitQuery()
                .SingleOrDefaultAsync();

            // Assert
            result.Should().BeNull();
        }
    }

    /// <summary>
    /// Tests that AsSplitQuery with single entity methods works with multiple fetch paths.
    /// </summary>
    [Fact]
    public async Task AsSplitQuery_WithFirstAsync_ShouldLoadMultipleFetchPaths()
    {
        // Arrange
        using (var session = _sessionFactory.OpenSession())
        using (var transaction = session.BeginTransaction())
        {
            var order = new TestOrder { Code = "ORD001" };

            var phase1 = new TestPhase { Name = "Phase1", Order = order };
            var phase2 = new TestPhase { Name = "Phase2", Order = order };

            var downtime1 = new TestDowntime { Reason = "Breakdown1", Phase = phase1 };
            var downtime2 = new TestDowntime { Reason = "Breakdown2", Phase = phase1 };
            var downtime3 = new TestDowntime { Reason = "Breakdown3", Phase = phase2 };

            phase1.Downtimes.Add(downtime1);
            phase1.Downtimes.Add(downtime2);
            phase2.Downtimes.Add(downtime3);

            order.Phases.Add(phase1);
            order.Phases.Add(phase2);

            await session.SaveAsync(order);
            await transaction.CommitAsync();
        }

        // Act
        using (var session = _sessionFactory.OpenSession())
        {
            var result = await session.Query<TestOrder>()
                .FetchMany(o => o.Phases)
                .ThenFetchMany(p => p.Downtimes)
                .AsSplitQuery()
                .FirstAsync();

            // Assert
            result.Should().NotBeNull();
            result.Phases.Should().HaveCount(2);

            var phase1 = result.Phases.FirstOrDefault(p => p.Name == "Phase1");
            var phase2 = result.Phases.FirstOrDefault(p => p.Name == "Phase2");

            phase1.Should().NotBeNull();
            phase2.Should().NotBeNull();

            phase1!.Downtimes.Should().HaveCount(2);
            phase2!.Downtimes.Should().HaveCount(1);
        }
    }
}
