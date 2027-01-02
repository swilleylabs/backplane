using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace Backplane.Data.MySql;

/// <summary>
/// Migrates every data module in <see cref="StartingAsync"/>, which the host finishes before it starts any other
/// hosted service, the web server included. An exception here stops the host.
/// </summary>
internal sealed class MigrationStartup(IEnumerable<MySqlModuleData> modules, IConfiguration configuration, MigrationRunner runner) : IHostedLifecycleService
{
    public async Task StartingAsync(CancellationToken cancellationToken)
    {
        foreach (var module in modules)
        {
            var connectionString = MySqlModuleDataExtensions.ConnectionString(configuration, module.ModuleId, module.ConnectionName);
            await runner.RunAsync(module.ModuleId, connectionString, module.MigrationsAssembly, cancellationToken);
        }
    }

    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StartedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StoppingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StoppedAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
