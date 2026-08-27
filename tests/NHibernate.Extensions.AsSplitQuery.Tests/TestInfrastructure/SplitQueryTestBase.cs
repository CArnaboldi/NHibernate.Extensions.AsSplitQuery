namespace NHibernate.Extensions.AsSplitQuery.Tests;

using NHibernate;
using NHibernate.Cfg;
using NHibernate.Dialect;
using NHibernate.Driver;
using NHibernate.Mapping.ByCode;
using NHibernate.Tool.hbm2ddl;
using System.Data.SQLite;
using Cascade = NHibernate.Mapping.ByCode.Cascade;

/// <summary>
/// Abstract base class for AsSplitQuery integration tests.
/// Provides NHibernate configuration, entity mapping, and schema export
/// using an in-memory SQLite database.
/// </summary>
public abstract class SplitQueryTestBase : IDisposable
{
    protected readonly ISessionFactory _sessionFactory;
    protected readonly SQLiteConnection _connection;

    protected SplitQueryTestBase()
    {
        // Create an in-memory SQLite connection that stays open
        _connection = new SQLiteConnection("Data Source=:memory:;Version=3;");
        _connection.Open();

        // Configure NHibernate
        var configuration = new Configuration();
        configuration.DataBaseIntegration(db =>
        {
            db.Dialect<SQLiteDialect>();
            db.Driver<SQLite20Driver>();
            db.ConnectionProvider<TestConnectionProvider>();
            db.LogSqlInConsole = false;
            db.LogFormattedSql = false;
        });

        // Store connection for the provider
        TestConnectionProvider.CurrentConnection = _connection;

        // Map entities using code-based mapping with HiLo generator for better SQLite compatibility
        var mapper = new ModelMapper();
        mapper.Class<TestOrder>(map =>
        {
            map.Table("TestOrders");
            map.Id(x => x.Id, m => m.Generator(Generators.Native));
            map.Property(x => x.Code, m => m.Length(50));
            map.Set(x => x.Phases,
                c => {
                    c.Key(k => k.Column("OrderId"));
                    c.Inverse(true);
                    c.Cascade(Cascade.All | Cascade.DeleteOrphans);
                    c.Lazy(CollectionLazy.Lazy);
                },
                r => r.OneToMany());
        });

        mapper.Class<TestPhase>(map =>
        {
            map.Table("TestPhases");
            map.Id(x => x.Id, m => m.Generator(Generators.Native));
            map.Property(x => x.Name, m => m.Length(100));
            map.ManyToOne(x => x.Order, m => { m.Column("OrderId"); m.NotNullable(true); });
            map.Set(x => x.Downtimes,
                c => {
                    c.Key(k => k.Column("PhaseId"));
                    c.Inverse(true);
                    c.Cascade(Cascade.All | Cascade.DeleteOrphans);
                    c.Lazy(CollectionLazy.Lazy);
                },
                r => r.OneToMany());
        });

        mapper.Class<TestDowntime>(map =>
        {
            map.Table("TestDowntimes");
            map.Id(x => x.Id, m => m.Generator(Generators.Native));
            map.Property(x => x.Reason, m => m.Length(200));
            map.ManyToOne(x => x.Phase, m => { m.Column("PhaseId"); m.NotNullable(true); });
        });

        configuration.AddMapping(mapper.CompileMappingForAllExplicitlyAddedEntities());

        _sessionFactory = configuration.BuildSessionFactory();

        // Create schema
        using var session = _sessionFactory.OpenSession();
        new SchemaExport(configuration).Execute(false, true, false, _connection, null);
    }

    /// <summary>
    /// Inserts a fully connected graph: <paramref name="orders"/> orders, each with
    /// <paramref name="phasesPerOrder"/> phases, each with <paramref name="downtimesPerPhase"/>
    /// downtimes. Returns through a session of its own so the querying session starts empty.
    /// </summary>
    protected void Seed(int orders, int phasesPerOrder, int downtimesPerPhase)
    {
        using var session = _sessionFactory.OpenSession();
        using var transaction = session.BeginTransaction();

        for (var o = 1; o <= orders; o++)
        {
            var order = new TestOrder { Code = $"ORD{o:000}" };
            for (var p = 1; p <= phasesPerOrder; p++)
            {
                var phase = new TestPhase { Name = $"Phase{p}", Order = order };
                for (var d = 1; d <= downtimesPerPhase; d++)
                    phase.Downtimes.Add(new TestDowntime { Reason = $"Reason{d}", Phase = phase });
                order.Phases.Add(phase);
            }
            session.Save(order);
        }

        transaction.Commit();
    }

    protected ISession OpenSession(SqlCapturingInterceptor interceptor)
        => _sessionFactory.WithOptions().Interceptor(interceptor).OpenSession();

    public virtual void Dispose()
    {
        _sessionFactory?.Dispose();
        _connection?.Close();
        _connection?.Dispose();
    }
}
