namespace NHibernate.Extensions.AsSplitQuery.Tests;

using FluentAssertions;
using NHibernate;
using NHibernate.Linq;
using System.Linq;

/// <summary>
/// A split query hand-populates NHibernate's persistent collections. These tests hold it to the
/// contract the real collection loader honours: after the query the session must still flush
/// cleanly, write only what the caller changed, and leave collections the caller already had
/// untouched.
/// </summary>
public class PersistenceContextSafetyTests : SplitQueryTestBase
{
    [Fact]
    public void SplitQuery_ThenFlush_DoesNotWriteAnything()
    {
        Seed(3, 2, 2);
        var interceptor = new SqlCapturingInterceptor();

        using var session = OpenSession(interceptor);
        using var transaction = session.BeginTransaction();

        session.Query<TestOrder>()
            .FetchMany(o => o.Phases)
            .ThenFetchMany(p => p.Downtimes)
            .AsSplitQuery()
            .ToList();

        interceptor.Clear();
        var flush = () => session.Flush();

        flush.Should().NotThrow("hydrating a collection must leave a snapshot behind, exactly as NHibernate's own loader does");
        interceptor.Writes.Should().BeEmpty("a read-only query must not make the session dirty");
    }

    [Fact]
    public void SplitQuery_ThenModifyChild_WritesOnlyThatChange()
    {
        Seed(2, 2, 0);
        var interceptor = new SqlCapturingInterceptor();

        using var session = OpenSession(interceptor);
        using var transaction = session.BeginTransaction();

        var orders = session.Query<TestOrder>().OrderBy(o => o.Id)
            .FetchMany(o => o.Phases)
            .AsSplitQuery()
            .ToList();

        orders[0].Phases.First().Name = "Renamed";

        interceptor.Clear();
        session.Flush();

        interceptor.Writes.Should().ContainSingle().Which.Should().StartWith("UPDATE TestPhases");
    }

    [Fact]
    public void SplitQuery_ThenAddChild_InsertsExactlyOneRow()
    {
        Seed(2, 1, 0);
        var interceptor = new SqlCapturingInterceptor();

        using var session = OpenSession(interceptor);
        using var transaction = session.BeginTransaction();

        var orders = session.Query<TestOrder>().OrderBy(o => o.Id)
            .FetchMany(o => o.Phases)
            .AsSplitQuery()
            .ToList();

        orders[0].Phases.Add(new TestPhase { Name = "Added", Order = orders[0] });

        interceptor.Clear();
        session.Flush();

        interceptor.Writes.Should().ContainSingle().Which.Should().StartWith("INSERT INTO TestPhases");
        session.Query<TestPhase>().Count().Should().Be(3);
    }

    [Fact]
    public void SplitQuery_WhenFirstParentIsAlreadyLoaded_StillHydratesTheOthers()
    {
        Seed(3, 2, 0);

        using var session = _sessionFactory.OpenSession();

        var alreadyLoaded = session.Query<TestOrder>().OrderBy(o => o.Id).First();
        NHibernateUtil.Initialize(alreadyLoaded.Phases);

        var orders = session.Query<TestOrder>().OrderBy(o => o.Id)
            .FetchMany(o => o.Phases)
            .AsSplitQuery()
            .ToList();

        orders.Should().OnlyContain(o => NHibernateUtil.IsInitialized(o.Phases),
            "an already loaded first parent must not short-circuit the whole fetch level");
        orders.Should().OnlyContain(o => o.Phases.Count == 2);
    }

    [Fact]
    public void SplitQuery_LeavesAnAlreadyLoadedCollectionUntouched()
    {
        Seed(2, 1, 0);
        var interceptor = new SqlCapturingInterceptor();

        using var session = OpenSession(interceptor);
        using var transaction = session.BeginTransaction();

        var orders = session.Query<TestOrder>().OrderBy(o => o.Id).ToList();
        NHibernateUtil.Initialize(orders[1].Phases);
        var pending = new TestPhase { Name = "Unflushed", Order = orders[1] };
        orders[1].Phases.Add(pending);

        session.Query<TestOrder>().OrderBy(o => o.Id)
            .FetchMany(o => o.Phases)
            .AsSplitQuery()
            .ToList();

        orders[1].Phases.Should().Contain(pending, "re-populating a loaded collection would discard unflushed changes");
    }
}
