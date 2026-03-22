namespace NHibernate.Extensions.AsSplitQuery.Tests;

using FluentAssertions;
using NHibernate.Extensions.AsSplitQuery;
using NHibernate.Linq;
using Xunit;

/// <summary>
/// Tests for AsSplitQuery with synchronous single entity query methods (First, Single, etc.).
/// </summary>
public class SingleEntityQuerySyncTests : SplitQueryTestBase
{
    /// <summary>
    /// Tests that AsSplitQuery works correctly with synchronous First() and loads nested collections.
    /// </summary>
    [Fact]
    public void AsSplitQuery_WithFirst_ShouldLoadNestedCollections()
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

            session.Save(order);
            transaction.Commit();
        }

        // Act
        using (var session = _sessionFactory.OpenSession())
        {
            var result = session.Query<TestOrder>()
                .FetchMany(o => o.Phases)
                .AsSplitQuery()
                .First();

            // Assert
            result.Should().NotBeNull();
            result.Phases.Should().HaveCount(2);
        }
    }

    /// <summary>
    /// Tests that AsSplitQuery works correctly with synchronous FirstOrDefault() and loads nested collections.
    /// </summary>
    [Fact]
    public void AsSplitQuery_WithFirstOrDefault_ShouldLoadNestedCollections()
    {
        // Arrange
        using (var session = _sessionFactory.OpenSession())
        using (var transaction = session.BeginTransaction())
        {
            var order = new TestOrder { Code = "ORD001" };
            var phase = new TestPhase { Name = "Phase1", Order = order };

            order.Phases.Add(phase);

            session.Save(order);
            transaction.Commit();
        }

        // Act
        using (var session = _sessionFactory.OpenSession())
        {
            var result = session.Query<TestOrder>()
                .Where(o => o.Code == "ORD001")
                .FetchMany(o => o.Phases)
                .AsSplitQuery()
                .FirstOrDefault();

            // Assert
            result.Should().NotBeNull();
            result!.Phases.Should().HaveCount(1);
        }
    }

    /// <summary>
    /// Tests that AsSplitQuery works correctly with synchronous Single() and loads nested collections.
    /// </summary>
    [Fact]
    public void AsSplitQuery_WithSingle_ShouldLoadNestedCollections()
    {
        // Arrange
        using (var session = _sessionFactory.OpenSession())
        using (var transaction = session.BeginTransaction())
        {
            var order = new TestOrder { Code = "ORD001" };
            var phase = new TestPhase { Name = "Phase1", Order = order };

            order.Phases.Add(phase);

            session.Save(order);
            transaction.Commit();
        }

        // Act
        using (var session = _sessionFactory.OpenSession())
        {
            var result = session.Query<TestOrder>()
                .Where(o => o.Code == "ORD001")
                .FetchMany(o => o.Phases)
                .AsSplitQuery()
                .Single();

            // Assert
            result.Should().NotBeNull();
            result.Phases.Should().HaveCount(1);
        }
    }

    /// <summary>
    /// Tests that AsSplitQuery works correctly with synchronous SingleOrDefault() and loads nested collections.
    /// </summary>
    [Fact]
    public void AsSplitQuery_WithSingleOrDefault_ShouldLoadNestedCollections()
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

            session.Save(order);
            transaction.Commit();
        }

        // Act
        using (var session = _sessionFactory.OpenSession())
        {
            var result = session.Query<TestOrder>()
                .Where(o => o.Code == "ORD001")
                .FetchMany(o => o.Phases)
                .AsSplitQuery()
                .SingleOrDefault();

            // Assert
            result.Should().NotBeNull();
            result!.Phases.Should().HaveCount(2);
        }
    }
}
