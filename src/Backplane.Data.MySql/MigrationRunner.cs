using System.Reflection;
using DbUp;
using Microsoft.Extensions.Logging;
using MySqlConnector;

namespace Backplane.Data.MySql;

/// <summary>Runs a module's pending migrations with DbUp, and records them in <c>dbup_history_&lt;moduleid&gt;</c>.</summary>
internal sealed class MigrationRunner(ILogger<MigrationRunner> logger)
{
    private const int LockTimeoutSeconds = 120;

    /// <summary>
    /// Runs the pending migrations. Throws, naming the module and the script, when one fails. Cancellation works until the
    /// scripts start: DbUp can't stop one, and stopping halfway would leave the schema between versions.
    /// </summary>
    public async Task RunAsync(string moduleId, string connectionString, Assembly migrationsAssembly, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(moduleId);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        ArgumentNullException.ThrowIfNull(migrationsAssembly);

        var scripts = MigrationScripts.Find(migrationsAssembly);

        // The lock belongs to this connection, so it is released even if the process dies. Without pooling, because
        // a pooled connection stays open after it is disposed and would keep the lock.
        var lockConnectionString = new MySqlConnectionStringBuilder(connectionString) { Pooling = false }.ConnectionString;
        await using var connection = new MySqlConnection(lockConnectionString);
        await connection.OpenAsync(cancellationToken);
        await AcquireLockAsync(connection, moduleId, cancellationToken);

        var result = DeployChanges.To
            .MySqlDatabase(connectionString)
            .WithScripts(scripts)
            .JournalToMySqlTable(connection.Database, $"dbup_history_{moduleId}")
            .WithVariablesDisabled()
            .WithoutTransaction() // MySQL commits DDL implicitly, so a transaction would promise a rollback it can't do.
            .LogToNowhere()
            .Build()
            .PerformUpgrade();

        if (!result.Successful)
        {
            throw new InvalidOperationException($"Migration '{result.ErrorScript?.Name ?? "(none)"}' of module '{moduleId}' failed.", result.Error);
        }

        logger.LogInformation("Ran {Count} migrations for module {ModuleId}", result.Scripts.Count(), moduleId);
    }

    /// <summary>Several host instances may start at once. The lock name includes the database because MySQL locks are server-wide.</summary>
    private static async Task AcquireLockAsync(MySqlConnection connection, string moduleId, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT GET_LOCK(SHA1(CONCAT('backplane:', DATABASE(), ':', @ModuleId)), @Timeout)";
        command.CommandTimeout = LockTimeoutSeconds + 10;
        command.Parameters.AddWithValue("@ModuleId", moduleId);
        command.Parameters.AddWithValue("@Timeout", LockTimeoutSeconds);
        if (await command.ExecuteScalarAsync(cancellationToken) is not (1 or 1L))
        {
            throw new InvalidOperationException($"Another instance has been migrating module '{moduleId}' for over {LockTimeoutSeconds} seconds.");
        }
    }
}
