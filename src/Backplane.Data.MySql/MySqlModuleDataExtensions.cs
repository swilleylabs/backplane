using System.Reflection;
using Dapper;
using ElementSql;
using ElementSql.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using MySqlConnector;

namespace Backplane.Data.MySql;

public static class MySqlModuleDataExtensions
{
    /// <summary>
    /// Gives a module a MySQL database. Registers an <see cref="IStorageManager"/> whose database name is the module id
    /// (<c>storage.StartSessionAsync("tasks")</c>), and runs the module's embedded <c>Migrations/V{n}__Description.sql</c>
    /// scripts at startup, before the host serves requests.
    /// </summary>
    /// <param name="services">The services passed to the module's <c>ConfigureServices</c>.</param>
    /// <param name="configuration">The configuration that holds the connection string.</param>
    /// <param name="moduleId">The module id. It also names the migration history table, <c>dbup_history_&lt;moduleid&gt;</c>.</param>
    /// <param name="connectionName">The name of the connection string, under <c>ConnectionStrings</c>.</param>
    /// <param name="migrationsAssembly">The assembly that embeds the scripts, normally the module's own.</param>
    public static IServiceCollection AddMySqlModuleData(
        this IServiceCollection services, IConfiguration configuration, string moduleId, string connectionName, Assembly migrationsAssembly)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentException.ThrowIfNullOrWhiteSpace(moduleId);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionName);
        ArgumentNullException.ThrowIfNull(migrationsAssembly);

        SqlMapper.AddTypeHandler(new DateOnlyHandler());
        services.AddElementSql(config => config.Databases.Add(moduleId, () => new MySqlConnection(ConnectionString(configuration, moduleId, connectionName))));
        services.TryAddSingleton<IStorageManager>(sp => new StorageManager(sp));

        services.AddSingleton(new MySqlModuleData(moduleId, connectionName, migrationsAssembly));
        services.TryAddSingleton<MigrationRunner>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, MigrationStartup>());
        return services;
    }

    internal static string ConnectionString(IConfiguration configuration, string moduleId, string connectionName) =>
        configuration.GetConnectionString(connectionName) is { Length: > 0 } connectionString
            ? connectionString
            : throw new InvalidOperationException($"Module '{moduleId}' needs the connection string '{connectionName}'. Set ConnectionStrings__{connectionName}.");
}
