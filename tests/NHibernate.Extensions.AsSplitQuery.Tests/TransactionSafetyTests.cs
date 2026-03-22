namespace NHibernate.Extensions.AsSplitQuery.Tests;

using FluentAssertions;
using NHibernate.Extensions.AsSplitQuery;
using NHibernate.Linq;
using Xunit;

/// <summary>
/// Tests that AsSplitQuery does not interfere with transaction management, dirty checking, or rollback.
/// </summary>
public class TransactionSafetyTests : SplitQueryTestBase
{
    /// <summary>
    /// Tests that AsSplitQuery does not interfere with transaction management.
    /// </summary>
    [Fact]
    public async Task AsSplitQuery_ShouldNotInterfere_WithTransactions()
    {
        // Arrange - Create initial data with 2 phases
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

        // Act - Load with AsSplitQuery, modify, and save
        using (var session = _sessionFactory.OpenSession())
        using (var transaction = session.BeginTransaction())
        {
            var order = await session.Query<TestOrder>()
                .Where(o => o.Code == "ORD001")
                .FetchMany(o => o.Phases)
                .AsSplitQuery()
                .FirstAsync();

            // Modify the order
            order.Code = "ORD001-MODIFIED";

            // Modify existing phases
            foreach (var phase in order.Phases)
            {
                phase.Name = phase.Name + "-UPDATED";
            }

            await transaction.CommitAsync();
        }

        // Assert - Verify changes were persisted
        using (var session = _sessionFactory.OpenSession())
        {
            var order = await session.Query<TestOrder>()
                .Where(o => o.Code == "ORD001-MODIFIED")
                .FetchMany(o => o.Phases)
                .AsSplitQuery()
                .FirstAsync();

            order.Code.Should().Be("ORD001-MODIFIED");
            order.Phases.Should().HaveCount(2);
            order.Phases.Should().OnlyContain(p => p.Name.EndsWith("-UPDATED"));
        }
    }

    /// <summary>
    /// Tests that AsSplitQuery does not break dirty checking.
    /// </summary>
    [Fact]
    public async Task AsSplitQuery_ShouldNotBreak_DirtyChecking()
    {
        // Arrange
        using (var session = _sessionFactory.OpenSession())
        using (var transaction = session.BeginTransaction())
        {
            var order = new TestOrder { Code = "ORD001" };
            await session.SaveAsync(order);
            await transaction.CommitAsync();
        }

        // Act - Load with AsSplitQuery and modify WITHOUT explicit save
        using (var session = _sessionFactory.OpenSession())
        using (var transaction = session.BeginTransaction())
        {
            var order = await session.Query<TestOrder>()
                .Where(o => o.Code == "ORD001")
                .AsSplitQuery()
                .FirstAsync();

            // Modify - NHibernate should detect this via dirty checking
            order.Code = "ORD001-DIRTY";

            // Flush should trigger UPDATE due to dirty checking
            await session.FlushAsync();
            await transaction.CommitAsync();
        }

        // Assert - Verify dirty checking worked
        using (var session = _sessionFactory.OpenSession())
        {
            var order = await session.Query<TestOrder>()
                .Where(o => o.Code == "ORD001-DIRTY")
                .FirstOrDefaultAsync();

            order.Should().NotBeNull("dirty checking should have persisted the change");
        }
    }

    /// <summary>
    /// Tests that AsSplitQuery does not cause unexpected database writes.
    /// </summary>
    [Fact]
    public async Task AsSplitQuery_ShouldNotCause_UnexpectedWrites()
    {
        // Arrange
        using (var session = _sessionFactory.OpenSession())
        using (var transaction = session.BeginTransaction())
        {
            var order = new TestOrder { Code = "ORD001" };
            var phase = new TestPhase { Name = "Phase1", Order = order };
            order.Phases.Add(phase);

            await session.SaveAsync(order);
            await transaction.CommitAsync();
        }

        // Act - Load with AsSplitQuery, do NOT modify, and flush
        using (var session = _sessionFactory.OpenSession())
        using (var transaction = session.BeginTransaction())
        {
            var order = await session.Query<TestOrder>()
                .FetchMany(o => o.Phases)
                .AsSplitQuery()
                .FirstAsync();

            // Do NOT modify anything

            // Flush should NOT generate any UPDATE statements
            await session.FlushAsync();
            await transaction.CommitAsync();
        }

        // Assert - Order should be unchanged
        using (var session = _sessionFactory.OpenSession())
        {
            var order = await session.Query<TestOrder>()
                .FetchMany(o => o.Phases)
                .FirstAsync();

            order.Code.Should().Be("ORD001");
            order.Phases.Should().HaveCount(1);
            order.Phases.First().Name.Should().Be("Phase1");
        }
    }

    /// <summary>
    /// Tests that AsSplitQuery works correctly when nested in a larger transaction.
    /// </summary>
    [Fact]
    public async Task AsSplitQuery_ShouldWork_WithinLargerTransaction()
    {
        // Arrange & Act - Perform multiple operations in one transaction
        using (var session = _sessionFactory.OpenSession())
        using (var transaction = session.BeginTransaction())
        {
            // Create an order
            var order1 = new TestOrder { Code = "ORD001" };
            await session.SaveAsync(order1);
            await session.FlushAsync();

            // Load with AsSplitQuery
            var loadedOrders = await session.Query<TestOrder>()
                .AsSplitQuery()
                .ToListAsync();

            // Create another order after AsSplitQuery
            var order2 = new TestOrder { Code = "ORD002" };
            await session.SaveAsync(order2);

            await transaction.CommitAsync();
        }

        // Assert - Both orders should be persisted
        using (var session = _sessionFactory.OpenSession())
        {
            var orders = await session.Query<TestOrder>().ToListAsync();
            orders.Should().HaveCount(2);
        }
    }

    /// <summary>
    /// Tests that rolling back a transaction after AsSplitQuery works correctly.
    /// </summary>
    [Fact]
    public async Task AsSplitQuery_ShouldRespect_TransactionRollback()
    {
        // Arrange
        using (var session = _sessionFactory.OpenSession())
        using (var transaction = session.BeginTransaction())
        {
            var order = new TestOrder { Code = "ORD001" };
            await session.SaveAsync(order);
            await transaction.CommitAsync();
        }

        // Act - Load with AsSplitQuery, modify, then rollback
        using (var session = _sessionFactory.OpenSession())
        using (var transaction = session.BeginTransaction())
        {
            var order = await session.Query<TestOrder>()
                .AsSplitQuery()
                .FirstAsync();

            order.Code = "ORD001-SHOULD-NOT-PERSIST";

            await transaction.RollbackAsync(); // Rollback instead of commit
        }

        // Assert - Changes should NOT be persisted
        using (var session = _sessionFactory.OpenSession())
        {
            var order = await session.Query<TestOrder>().FirstAsync();
            order.Code.Should().Be("ORD001", "transaction was rolled back");
        }
    }
}
