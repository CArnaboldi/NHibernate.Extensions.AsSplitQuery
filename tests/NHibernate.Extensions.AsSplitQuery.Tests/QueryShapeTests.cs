namespace NHibernate.Extensions.AsSplitQuery.Tests;

using FluentAssertions;
using NHibernate.Linq;
using System.Linq;
using System.Threading.Tasks;

/// <summary>
/// Covers the query shapes a repository applying AsSplitQuery() centrally will inevitably hit:
/// aggregates, projections, and reference fetches that carry no collection at all.
/// </summary>
public class QueryShapeTests : SplitQueryTestBase
{
    [Fact]
    public void Count_AfterAsSplitQuery_ReturnsTheRowCount()
    {
        Seed(4, 2, 0);
        using var session = _sessionFactory.OpenSession();

        var count = session.Query<TestOrder>()
            .FetchMany(o => o.Phases)
            .AsSplitQuery()
            .Count();

        count.Should().Be(4);
    }

    [Fact]
    public void Any_AfterAsSplitQuery_ReturnsTrueWhenRowsExist()
    {
        Seed(1, 1, 0);
        using var session = _sessionFactory.OpenSession();

        session.Query<TestOrder>()
            .FetchMany(o => o.Phases)
            .AsSplitQuery()
            .Any()
            .Should().BeTrue();
    }

    [Fact]
    public void Projection_AfterAsSplitQuery_ReturnsTheProjectedValues()
    {
        Seed(3, 1, 0);
        using var session = _sessionFactory.OpenSession();

        var codes = session.Query<TestOrder>()
            .FetchMany(o => o.Phases)
            .AsSplitQuery()
            .OrderBy(o => o.Id)
            .Select(o => o.Code)
            .ToList();

        codes.Should().Equal("ORD001", "ORD002", "ORD003");
    }

    [Fact]
    public void ReferenceFetch_AfterAsSplitQuery_LoadsTheReference()
    {
        Seed(2, 2, 0);
        using var session = _sessionFactory.OpenSession();

        var phases = session.Query<TestPhase>()
            .Fetch(p => p.Order)
            .AsSplitQuery()
            .ToList();

        phases.Should().HaveCount(4);
        phases.Should().OnlyContain(p => NHibernateUtil.IsInitialized(p.Order));
    }

    [Fact]
    public void ReferenceFetch_FollowedByCollectionFetch_HydratesTheNestedCollection()
    {
        Seed(1, 2, 3);
        using var session = _sessionFactory.OpenSession();

        var downtimes = session.Query<TestDowntime>()
            .Fetch(d => d.Phase)
            .ThenFetchMany(p => p.Downtimes)
            .AsSplitQuery()
            .ToList();

        downtimes.Should().HaveCount(6);
        downtimes.Should().OnlyContain(d => NHibernateUtil.IsInitialized(d.Phase.Downtimes));
        downtimes.Should().OnlyContain(d => d.Phase.Downtimes.Count == 3);
    }

    [Fact]
    public async Task ProjectionAsync_AfterAsSplitQuery_ReturnsTheProjectedValues()
    {
        Seed(2, 1, 0);
        using var session = _sessionFactory.OpenSession();

        var codes = await session.Query<TestOrder>()
            .FetchMany(o => o.Phases)
            .AsSplitQuery()
            .OrderBy(o => o.Id)
            .Select(o => o.Code)
            .ToListAsync();

        codes.Should().Equal("ORD001", "ORD002");
    }
}
