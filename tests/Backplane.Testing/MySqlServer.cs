using System.Reflection;
using Backplane.Data.MySql;
using Microsoft.Extensions.Logging.Abstractions;
using MySqlConnector;
using Testcontainers.MySql;

namespace Backplane.Testing;

/// <summary>A MySQL 8 container for integration tests. Each test class or test takes its own database on it.</summary>
public sealed class MySqlServer : IAsyncDisposable
{
    private readonly MySqlContainer _container = new MySqlBuilder("mysql:8.4").WithUsername("root").Build();

    private MySqlServer()
    {
    }

    public static async Task<MySqlServer> StartAsync()
    {
        var server = new MySqlServer();
        await server._container.StartAsync();
        return server;
    }

    /// <summary>Creates an empty database and returns its connection string.</summary>
    public async Task<string> CreateDatabaseAsync(CancellationToken cancellationToken)
    {
        var name = "test_" + Guid.NewGuid().ToString("N");
        await using var connection = new MySqlConnection(_container.GetConnectionString());
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = $"CREATE DATABASE {name}"; // An identifier can't be a parameter. The name is generated above.
        await command.ExecuteNonQueryAsync(cancellationToken);
        return new MySqlConnectionStringBuilder(_container.GetConnectionString()) { Database = name }.ConnectionString;
    }

    /// <summary>Creates a database with a module's schema, applied by the runner the host uses.</summary>
    public async Task<string> CreateModuleDatabaseAsync(string moduleId, Assembly migrationsAssembly, CancellationToken cancellationToken)
    {
        var connectionString = await CreateDatabaseAsync(cancellationToken);
        await new MigrationRunner(NullLogger<MigrationRunner>.Instance).RunAsync(moduleId, connectionString, migrationsAssembly, cancellationToken);
        return connectionString;
    }

    public ValueTask DisposeAsync() => _container.DisposeAsync();
}
