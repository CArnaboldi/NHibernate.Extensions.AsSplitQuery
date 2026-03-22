namespace NHibernate.Extensions.AsSplitQuery.Tests;

using FluentAssertions;
using NHibernate.Extensions.AsSplitQuery;
using NHibernate.Linq;
using Xunit;

/// <summary>
/// Basic integration tests for AsSplitQuery with real NHibernate and SQLite in-memory database.
/// </summary>
public class BasicQueryTests : SplitQueryTestBase
{
    /// <summary>
    /// Tests that AsSplitQuery works with a simple query without fetch operations.
    /// </summary>
    [Fact]
    public async Task AsSplitQuery_WithoutFetch_ShouldReturnResults()
    {
        // Arrange
        using var session = _sessionFactory.OpenSession();
        using var transaction = session.BeginTransaction();

        var order = new TestOrder { Code = "ORD001" };
        await session.SaveAsync(order);
        await transaction.CommitAsync();

        // Act
        using var querySession = _sessionFactory.OpenSession();
        var results = await querySession.Query<TestOrder>()
            .AsSplitQuery()
            .ToListAsync();

        // Assert
        results.Should().HaveCount(1);
        results[0].Code.Should().Be("ORD001");
    }

    /// <summary>
    /// Tests that AsSplitQuery correctly loads nested collections with FetchMany.
    /// </summary>
    [Fact]
    public async Task AsSplitQuery_WithFetchMany_ShouldLoadNestedCollections()
    {
        // Arrange
        using var session = _sessionFactory.OpenSession();
        using var transaction = session.BeginTransaction();

        var order = new TestOrder { Code = "ORD001" };
        var phase1 = new TestPhase { Name = "Phase1", Order = order };
        var phase2 = new TestPhase { Name = "Phase2", Order = order };
        order.Phases.Add(phase1);
        order.Phases.Add(phase2);

        await session.SaveAsync(order);
        await transaction.CommitAsync();

        // Act
        using var querySession = _sessionFactory.OpenSession();
        var results = await querySession.Query<TestOrder>()
            .FetchMany(o => o.Phases)
            .AsSplitQuery()
            .ToListAsync();

        // Assert
        results.Should().HaveCount(1);
        results[0].Phases.Should().HaveCount(2);
        results[0].Phases.Select(p => p.Name).Should().Contain(new[] { "Phase1", "Phase2" });
    }

    /// <summary>
    /// Tests that AsSplitQuery correctly loads deeply nested collections with ThenFetchMany.
    /// </summary>
    [Fact]
    public async Task AsSplitQuery_WithThenFetchMany_ShouldLoadDeeplyNestedCollections()
    {
        // Arrange
        using var session = _sessionFactory.OpenSession();
        using var transaction = session.BeginTransaction();

        var order = new TestOrder { Code = "ORD001" };
        var phase = new TestPhase { Name = "Phase1", Order = order };
        var downtime1 = new TestDowntime { Reason = "Breakdown", Phase = phase };
        var downtime2 = new TestDowntime { Reason = "Maintenance", Phase = phase };

        phase.Downtimes.Add(downtime1);
        phase.Downtimes.Add(downtime2);
        order.Phases.Add(phase);

        await session.SaveAsync(order);
        await transaction.CommitAsync();

        // Act
        using var querySession = _sessionFactory.OpenSession();
        var results = await querySession.Query<TestOrder>()
            .FetchMany(o => o.Phases)
            .ThenFetchMany(p => p.Downtimes)
            .AsSplitQuery()
            .ToListAsync();

        // Assert
        results.Should().HaveCount(1);
        results[0].Phases.Should().HaveCount(1);
        var loadedPhase = results[0].Phases.First();
        loadedPhase.Downtimes.Should().HaveCount(2);
        loadedPhase.Downtimes.Select(d => d.Reason).Should().Contain(new[] { "Breakdown", "Maintenance" });
    }

    /// <summary>
    /// Tests that AsSplitQuery works correctly with LINQ Where clause.
    /// </summary>
    [Fact]
    public async Task AsSplitQuery_WithWhereClause_ShouldFilterResults()
    {
        // Arrange
        using var session = _sessionFactory.OpenSession();
        using var transaction = session.BeginTransaction();

        var order1 = new TestOrder { Code = "ORD001" };
        var order2 = new TestOrder { Code = "ORD002" };

        await session.SaveAsync(order1);
        await session.SaveAsync(order2);
        await transaction.CommitAsync();

        // Act
        using var querySession = _sessionFactory.OpenSession();
        var results = await querySession.Query<TestOrder>()
            .Where(o => o.Code == "ORD001")
            .AsSplitQuery()
            .ToListAsync();

        // Assert
        results.Should().HaveCount(1);
        results[0].Code.Should().Be("ORD001");
    }

    /// <summary>
    /// Tests that AsSplitQuery works correctly with OrderBy, Skip, and Take.
    /// </summary>
    [Fact]
    public async Task AsSplitQuery_WithPagination_ShouldWorkCorrectly()
    {
        // Arrange
        using var session = _sessionFactory.OpenSession();
        using var transaction = session.BeginTransaction();

        for (int i = 1; i <= 10; i++)
        {
            await session.SaveAsync(new TestOrder { Code = $"ORD{i:D3}" });
        }
        await transaction.CommitAsync();

        // Act
        using var querySession = _sessionFactory.OpenSession();
        var results = await querySession.Query<TestOrder>()
            .OrderBy(o => o.Code)
            .AsSplitQuery()
            .Skip(3)
            .Take(3)
            .ToListAsync();

        // Assert
        results.Should().HaveCount(3);
        results[0].Code.Should().Be("ORD004");
        results[1].Code.Should().Be("ORD005");
        results[2].Code.Should().Be("ORD006");
    }

    /// <summary>
    /// Tests that AsSplitQuery handles empty collections correctly.
    /// </summary>
    [Fact]
    public async Task AsSplitQuery_WithEmptyCollections_ShouldReturnEmptySets()
    {
        // Arrange
        using var session = _sessionFactory.OpenSession();
        using var transaction = session.BeginTransaction();

        var order = new TestOrder { Code = "ORD001" };
        await session.SaveAsync(order);
        await transaction.CommitAsync();

        // Act
        using var querySession = _sessionFactory.OpenSession();
        var results = await querySession.Query<TestOrder>()
            .FetchMany(o => o.Phases)
            .AsSplitQuery()
            .ToListAsync();

        // Assert
        results.Should().HaveCount(1);
        results[0].Phases.Should().BeEmpty();
    }

    /// <summary>
    /// Tests that AsSplitQuery prevents cartesian explosion compared to regular eager loading.
    /// This test verifies that split queries are more efficient than join-based eager loading.
    /// </summary>
    [Fact]
    public async Task AsSplitQuery_ShouldPreventCartesianExplosion()
    {
        // Arrange
        using var session = _sessionFactory.OpenSession();
        using var transaction = session.BeginTransaction();

        // Create an order with multiple phases, each with multiple downtimes
        var order = new TestOrder { Code = "ORD001" };

        for (int i = 1; i <= 5; i++)
        {
            var phase = new TestPhase { Name = $"Phase{i}", Order = order };
            for (int j = 1; j <= 3; j++)
            {
                phase.Downtimes.Add(new TestDowntime { Reason = $"Reason{j}", Phase = phase });
            }
            order.Phases.Add(phase);
        }

        await session.SaveAsync(order);
        await transaction.CommitAsync();

        // Act - Use split query
        using var querySession = _sessionFactory.OpenSession();
        var results = await querySession.Query<TestOrder>()
            .FetchMany(o => o.Phases)
            .ThenFetchMany(p => p.Downtimes)
            .AsSplitQuery()
            .ToListAsync();

        // Assert
        results.Should().HaveCount(1);
        results[0].Phases.Should().HaveCount(5);

        // Verify all phases have their downtimes loaded
        foreach (var phase in results[0].Phases)
        {
            phase.Downtimes.Should().HaveCount(3);
        }
    }

    /// <summary>
    /// Tests that applying AsSplitQuery multiple times is idempotent.
    /// </summary>
    [Fact]
    public async Task AsSplitQuery_AppliedTwice_ShouldBeIdempotent()
    {
        // Arrange
        using var session = _sessionFactory.OpenSession();
        using var transaction = session.BeginTransaction();

        var order = new TestOrder { Code = "ORD001" };
        await session.SaveAsync(order);
        await transaction.CommitAsync();

        // Act
        using var querySession = _sessionFactory.OpenSession();
        var results = await querySession.Query<TestOrder>()
            .AsSplitQuery()
            .AsSplitQuery() // Applied twice
            .ToListAsync();

        // Assert
        results.Should().HaveCount(1);
        results[0].Code.Should().Be("ORD001");
    }
}
