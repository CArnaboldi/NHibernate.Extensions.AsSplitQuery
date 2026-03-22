namespace NHibernate.Extensions.AsSplitQuery.Tests;

/// <summary>
/// Test entities for AsSplitQuery integration tests.
/// These mirror the real entities but are simplified for testing.
/// </summary>
public class TestOrder
{
    public virtual int Id { get; set; }
    public virtual string Code { get; set; } = string.Empty;
    public virtual ISet<TestPhase> Phases { get; set; } = new HashSet<TestPhase>();
}

public class TestPhase
{
    public virtual int Id { get; set; }
    public virtual string Name { get; set; } = string.Empty;
    public virtual TestOrder Order { get; set; } = null!;
    public virtual ISet<TestDowntime> Downtimes { get; set; } = new HashSet<TestDowntime>();
}

public class TestDowntime
{
    public virtual int Id { get; set; }
    public virtual string Reason { get; set; } = string.Empty;
    public virtual TestPhase Phase { get; set; } = null!;
}
