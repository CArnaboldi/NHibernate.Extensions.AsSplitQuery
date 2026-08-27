namespace NHibernate.Extensions.AsSplitQuery.Tests;

using FluentAssertions;
using NHibernate.Linq;
using System;
using System.Linq;

/// <summary>
/// A child query filters on the parent identifiers with an IN clause. Emitting one parameter per
/// root row breaks past SQL Server's 2100-parameter ceiling and Oracle's 1000-item IN list, so the
/// identifiers have to be batched.
/// </summary>
public class ParentIdBatchingTests : SplitQueryTestBase
{
    private readonly int _originalBatchSize = AsSplitQueryOptions.ParentIdBatchSize;

    [Fact]
    public void ChildQuery_NeverExceedsTheConfiguredBatchSize()
    {
        AsSplitQueryOptions.ParentIdBatchSize = 100;
        Seed(250, 1, 0);
        var interceptor = new SqlCapturingInterceptor();

        using var session = OpenSession(interceptor);
        var orders = session.Query<TestOrder>()
            .FetchMany(o => o.Phases)
            .AsSplitQuery()
            .ToList();

        var childQueries = interceptor.Selects.Where(s => s.Contains("TestPhases")).ToList();

        orders.Should().HaveCount(250);
        orders.Should().OnlyContain(o => o.Phases.Count == 1, "batching must not lose any child row");
        childQueries.Should().HaveCount(3, "250 parents at 100 per batch is three queries");
        childQueries.Should().OnlyContain(sql => sql.Count(c => c == '?') <= 100);
    }

    [Fact]
    public void ChildQuery_StaysASingleStatementBelowTheBatchSize()
    {
        AsSplitQueryOptions.ParentIdBatchSize = 500;
        Seed(20, 1, 0);
        var interceptor = new SqlCapturingInterceptor();

        using var session = OpenSession(interceptor);
        session.Query<TestOrder>().FetchMany(o => o.Phases).AsSplitQuery().ToList();

        interceptor.Selects.Count(s => s.Contains("TestPhases")).Should().Be(1);
    }

    [Fact]
    public void BatchSize_RejectsNonPositiveValues()
    {
        var setZero = () => AsSplitQueryOptions.ParentIdBatchSize = 0;
        setZero.Should().Throw<ArgumentOutOfRangeException>();
    }

    public override void Dispose()
    {
        AsSplitQueryOptions.ParentIdBatchSize = _originalBatchSize;
        base.Dispose();
    }
}
