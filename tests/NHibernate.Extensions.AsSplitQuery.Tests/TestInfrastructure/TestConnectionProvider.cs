namespace NHibernate.Extensions.AsSplitQuery.Tests;

using NHibernate.Connection;
using NHibernate.Driver;
using System.Data.Common;
using System.Data.SQLite;

/// <summary>
/// Custom connection provider for in-memory SQLite testing.
/// Uses AsyncLocal to ensure each test class instance has its own connection,
/// enabling parallel execution across test classes.
/// </summary>
public class TestConnectionProvider : IConnectionProvider
{
    private static readonly AsyncLocal<SQLiteConnection?> _currentConnection = new();

    public static SQLiteConnection? CurrentConnection
    {
        get => _currentConnection.Value;
        set => _currentConnection.Value = value;
    }

    private IDriver _driver = new SQLite20Driver();

    public void Dispose()
    {
    }

    public void CloseConnection(DbConnection conn)
    {
    }

    public DbConnection GetConnection()
    {
        return CurrentConnection ?? throw new InvalidOperationException("Test connection not initialized for this execution context");
    }

    public Task<DbConnection> GetConnectionAsync(CancellationToken cancellationToken)
    {
        return Task.FromResult(GetConnection());
    }

    public IDriver Driver
    {
        get => _driver;
        set => _driver = value;
    }

    public void Configure(IDictionary<string, string> settings)
    {
        _driver = new SQLite20Driver();
    }
}
