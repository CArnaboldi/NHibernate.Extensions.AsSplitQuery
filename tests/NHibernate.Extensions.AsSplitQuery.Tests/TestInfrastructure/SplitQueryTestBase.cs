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
                    c.Lazy(CollectionLazy.NoLazy);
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
                    c.Lazy(CollectionLazy.NoLazy);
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

    public void Dispose()
    {
        _sessionFactory?.Dispose();
        _connection?.Close();
        _connection?.Dispose();
    }
}
