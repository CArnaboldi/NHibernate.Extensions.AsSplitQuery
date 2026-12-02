using System.Data.Common;
using System.Data.SQLite;
using Microsoft.Data.SqlClient;
using NHibernate.Cfg;
using NHibernate.Tool.hbm2ddl;

namespace NHibernate.Extensions.AsSplitQuery.Tests.Infrastructure;

/// <summary>
/// The seeded database shared by the whole suite: a temporary SQLite file by default, or a throwaway SQL Server
/// database when <c>ASSPLIT_TEST_SQLSERVER</c> holds a connection string to <c>master</c>. Dropped on dispose.
/// </summary>
public sealed class TestDatabase : IDisposable
{
    public const string SqlServerVariable = "ASSPLIT_TEST_SQLSERVER";
    private const string SqlServerDatabasePrefix = "probe_assplit_t";

    private readonly string _connectionString;
    private readonly string? _masterConnectionString;
    private readonly string? _sqlServerDatabase;
    private readonly string? _sqliteFile;

    public ISessionFactory Factory { get; }
    public bool IsSqlServer => _masterConnectionString != null;

    public TestDatabase()
    {
        _masterConnectionString = System.Environment.GetEnvironmentVariable(SqlServerVariable);
        if (IsSqlServer)
        {
            _sqlServerDatabase = SqlServerDatabasePrefix + Guid.NewGuid().ToString("N")[..8];
            _connectionString = new SqlConnectionStringBuilder(_masterConnectionString) { InitialCatalog = _sqlServerDatabase }.ConnectionString;
            _executeOnMaster($"CREATE DATABASE [{_sqlServerDatabase}]");
        }
        else
        {
            _sqliteFile = Path.Combine(Path.GetTempPath(), $"assplit-tests-{Guid.NewGuid():N}.sqlite");
            _connectionString = $"Data Source={_sqliteFile};Version=3;BinaryGUID=False";
        }

        var configuration = _configuration();
        new SchemaExport(configuration).Create(false, true);
        using (var connection = OpenConnection()) TestData.Seed(connection);
        Factory = configuration.BuildSessionFactory();
    }

    /// <summary>A session on the shared database, with the tenant filter enabled when <paramref name="tenant"/> is given.</summary>
    public ISession OpenSession(int? tenant = null)
    {
        var session = Factory.OpenSession();
        if (tenant != null) session.EnableFilter("tenant").SetParameter("tid", tenant.Value);
        return session;
    }

    /// <summary>Statements prepared so far; one per database round trip, futures batches included.</summary>
    public long StatementCount => Factory.Statistics.PrepareStatementCount;

    public DbConnection OpenConnection()
    {
        DbConnection connection = IsSqlServer ? new SqlConnection(_connectionString) : new SQLiteConnection(_connectionString);
        connection.Open();
        return connection;
    }

    public void Dispose()
    {
        Factory.Dispose();
        if (IsSqlServer)
        {
            SqlConnection.ClearAllPools();
            _executeOnMaster($"ALTER DATABASE [{_sqlServerDatabase}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{_sqlServerDatabase}]");
            return;
        }
        SQLiteConnection.ClearAllPools();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        File.Delete(_sqliteFile!);
    }

    private Configuration _configuration()
    {
        var configuration = new Configuration();
        configuration.SetProperty(NHibernate.Cfg.Environment.ConnectionString, _connectionString);
        configuration.SetProperty(NHibernate.Cfg.Environment.GenerateStatistics, "true");
        if (IsSqlServer)
        {
            configuration.SetProperty(NHibernate.Cfg.Environment.ConnectionDriver, typeof(NHibernate.Driver.MicrosoftDataSqlClientDriver).AssemblyQualifiedName);
            configuration.SetProperty(NHibernate.Cfg.Environment.Dialect, typeof(NHibernate.Dialect.MsSql2012Dialect).AssemblyQualifiedName);
        }
        else
        {
            configuration.SetProperty(NHibernate.Cfg.Environment.ConnectionDriver, typeof(NHibernate.Driver.SQLite20Driver).AssemblyQualifiedName);
            configuration.SetProperty(NHibernate.Cfg.Environment.Dialect, typeof(NHibernate.Dialect.SQLiteDialect).AssemblyQualifiedName);
        }
        configuration.AddResource("NHibernate.Extensions.AsSplitQuery.Tests.Infrastructure.TestMapping.hbm.xml", typeof(TestDatabase).Assembly);
        return configuration;
    }

    private void _executeOnMaster(string sql)
    {
        using var connection = new SqlConnection(_masterConnectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }
}

[CollectionDefinition(Name)]
public sealed class DatabaseCollection : ICollectionFixture<TestDatabase>
{
    public const string Name = "database";
}
