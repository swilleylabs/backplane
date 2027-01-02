using Backplane.Data.MySql;
using Backplane.Modules.MarketCycles.Tests;
using Backplane.Testing;
using ElementSql.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

[assembly: AssemblyFixture(typeof(MySqlFixture))]

namespace Backplane.Modules.MarketCycles.Tests;

/// <summary>One MySQL container for the whole test assembly.</summary>
public sealed class MySqlFixture : IAsyncLifetime
{
    private MySqlServer? _server;

    public async ValueTask InitializeAsync() => _server = await MySqlServer.StartAsync();

    public async ValueTask DisposeAsync()
    {
        if (_server is not null)
        {
            await _server.DisposeAsync();
        }
    }

    /// <summary>A new database with the module's schema, so a test never sees another test's runs.</summary>
    internal async Task<IStorageManager> CreateStorageAsync(CancellationToken cancellationToken)
    {
        var connectionString = await _server!.CreateModuleDatabaseAsync(MarketCyclesModule.ModuleId, typeof(MarketCyclesModule).Assembly, cancellationToken);
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection([new("ConnectionStrings:test", connectionString)]).Build();
        services.AddMySqlModuleData(configuration, MarketCyclesModule.ModuleId, "test", typeof(MarketCyclesModule).Assembly);
        return services.BuildServiceProvider().GetRequiredService<IStorageManager>();
    }
}
