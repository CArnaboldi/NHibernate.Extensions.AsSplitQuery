namespace NHibernate.Extensions.AsSplitQuery.Tests;

using FluentAssertions;
using NHibernate.Extensions.AsSplitQuery;
using NHibernate.Linq;
using Xunit;

/// <summary>
/// Tests for AsSplitQuery with collection query methods (ToList, ToListAsync).
/// </summary>
public class CollectionQueryMethodTests : SplitQueryTestBase
{
    /// <summary>
    /// Tests that AsSplitQuery works correctly with synchronous ToList() and loads nested collections.
    /// </summary>
    [Fact]
    public void AsSplitQuery_WithToList_ShouldLoadNestedCollections()
    {
        // Arrange
        using (var session = _sessionFactory.OpenSession())
        using (var transaction = session.BeginTransaction())
        {
            var order1 = new TestOrder { Code = "ORD001" };
            var order2 = new TestOrder { Code = "ORD002" };

            var phase1 = new TestPhase { Name = "Phase1", Order = order1 };
            var phase2 = new TestPhase { Name = "Phase2", Order = order2 };

            var downtime1 = new TestDowntime { Reason = "Breakdown1", Phase = phase1 };
            var downtime2 = new TestDowntime { Reason = "Breakdown2", Phase = phase2 };

            phase1.Downtimes.Add(downtime1);
            phase2.Downtimes.Add(downtime2);
            order1.Phases.Add(phase1);
            order2.Phases.Add(phase2);

            session.Save(order1);
            session.Save(order2);
            transaction.Commit();
        }

        // Act
        using (var session = _sessionFactory.OpenSession())
        {
            var results = session.Query<TestOrder>()
                .FetchMany(o => o.Phases)
                .ThenFetchMany(p => p.Downtimes)
                .AsSplitQuery()
                .ToList();

            // Assert
            results.Should().HaveCount(2);
            results.Should().OnlyContain(o => o.Phases.Count == 1);
            results.SelectMany(o => o.Phases).Should().OnlyContain(p => p.Downtimes.Count == 1);
        }
    }

    /// <summary>
    /// Tests that AsSplitQuery works correctly with async ToListAsync() and loads nested collections with multiple orders.
    /// </summary>
    [Fact]
    public async Task AsSplitQuery_WithToListAsync_ShouldLoadNestedCollections()
    {
        // Arrange
        using (var session = _sessionFactory.OpenSession())
        using (var transaction = session.BeginTransaction())
        {
            var order1 = new TestOrder { Code = "ORD001" };
            var order2 = new TestOrder { Code = "ORD002" };
            var order3 = new TestOrder { Code = "ORD003" };

            var phase1 = new TestPhase { Name = "Phase1", Order = order1 };
            var phase2 = new TestPhase { Name = "Phase2", Order = order1 };
            var phase3 = new TestPhase { Name = "Phase3", Order = order2 };
            var phase4 = new TestPhase { Name = "Phase4", Order = order3 };

            var downtime1 = new TestDowntime { Reason = "Breakdown1", Phase = phase1 };
            var downtime2 = new TestDowntime { Reason = "Breakdown2", Phase = phase2 };
            var downtime3 = new TestDowntime { Reason = "Breakdown3", Phase = phase3 };

            phase1.Downtimes.Add(downtime1);
            phase2.Downtimes.Add(downtime2);
            phase3.Downtimes.Add(downtime3);

            order1.Phases.Add(phase1);
            order1.Phases.Add(phase2);
            order2.Phases.Add(phase3);
            order3.Phases.Add(phase4);

            await session.SaveAsync(order1);
            await session.SaveAsync(order2);
            await session.SaveAsync(order3);
            await transaction.CommitAsync();
        }

        // Act
        using (var session = _sessionFactory.OpenSession())
        {
            var results = await session.Query<TestOrder>()
                .FetchMany(o => o.Phases)
                .ThenFetchMany(p => p.Downtimes)
                .AsSplitQuery()
                .ToListAsync();

            // Assert
            results.Should().HaveCount(3);

            var order1 = results.FirstOrDefault(o => o.Code == "ORD001");
            var order2 = results.FirstOrDefault(o => o.Code == "ORD002");
            var order3 = results.FirstOrDefault(o => o.Code == "ORD003");

            order1.Should().NotBeNull();
            order2.Should().NotBeNull();
            order3.Should().NotBeNull();

            order1!.Phases.Should().HaveCount(2);
            order2!.Phases.Should().HaveCount(1);
            order3!.Phases.Should().HaveCount(1);

            order1.Phases.SelectMany(p => p.Downtimes).Should().HaveCount(2);
            order2.Phases.SelectMany(p => p.Downtimes).Should().HaveCount(1);
            order3.Phases.SelectMany(p => p.Downtimes).Should().BeEmpty();
        }
    }
}
