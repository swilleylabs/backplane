using ElementSql;
using ElementSql.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using MySqlConnector;

namespace Backplane.Data.MySql.Tests;

[Trait("Category", "Integration")]
public sealed class MigrationRunnerTests(MySqlFixture mysql)
{
    private static readonly MigrationRunner _runner = new(NullLogger<MigrationRunner>.Instance);

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task RunAsync_OnEmptyDatabase_RunsEveryScriptInOrder()
    {
        var database = await mysql.Server.CreateDatabaseAsync(Cancellation);

        await RunAsync(database);

        Assert.Equal("green", await ScalarAsync(database, "SELECT Color FROM sample_items"));
        Assert.Equal(3L, await ScalarAsync(database, "SELECT COUNT(*) FROM dbup_history_sample"));
    }

    [Fact]
    public async Task RunAsync_WhenRunAgain_DoesNotRepeatScripts()
    {
        var database = await mysql.Server.CreateDatabaseAsync(Cancellation);
        await RunAsync(database);

        await RunAsync(database);

        Assert.Equal(1L, await ScalarAsync(database, "SELECT COUNT(*) FROM sample_items"));
    }

    [Fact]
    public async Task RunAsync_FromSeveralInstancesAtOnce_RunsScriptsOnce()
    {
        var database = await mysql.Server.CreateDatabaseAsync(Cancellation);

        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(() => RunAsync(database), Cancellation)));

        Assert.Equal(1L, await ScalarAsync(database, "SELECT COUNT(*) FROM sample_items"));
    }

    [Fact]
    public async Task RunAsync_WhenScriptFails_NamesModuleAndScript()
    {
        var database = await mysql.Server.CreateDatabaseAsync(Cancellation);
        await ScalarAsync(database, "CREATE TABLE sample_items (Id INT)");

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => RunAsync(database));

        Assert.Contains("'V1__Create_items.sql' of module 'sample' failed", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task HostStart_WithDataModule_MigratesBeforeOtherServicesStart()
    {
        var database = await mysql.Server.CreateDatabaseAsync(Cancellation);
        var builder = CreateBuilder(new() { ["ConnectionStrings:main"] = database });
        builder.Services.AddSingleton(new CountsItemsOnStart(database));
        builder.Services.AddHostedService(sp => sp.GetRequiredService<CountsItemsOnStart>());
        builder.Services.AddMySqlModuleData(builder.Configuration, "sample", "main", typeof(MigrationRunnerTests).Assembly);
        using var host = builder.Build();

        await host.StartAsync(Cancellation);

        Assert.Equal(1L, host.Services.GetRequiredService<CountsItemsOnStart>().Seen);
    }

    [Fact]
    public async Task HostStart_WithoutConnectionString_FailsNamingModuleAndConnection()
    {
        var builder = CreateBuilder([]);
        builder.Services.AddMySqlModuleData(builder.Configuration, "sample", "main", typeof(MigrationRunnerTests).Assembly);
        using var host = builder.Build();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => host.StartAsync(Cancellation));

        Assert.Contains("Module 'sample' needs the connection string 'main'", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task HostStart_WithTwoDataModules_GivesEachItsOwnHistoryAndSession()
    {
        var first = await mysql.Server.CreateDatabaseAsync(Cancellation);
        var second = await mysql.Server.CreateDatabaseAsync(Cancellation);
        var builder = CreateBuilder(new() { ["ConnectionStrings:first"] = first, ["ConnectionStrings:second"] = second });
        builder.Services.AddMySqlModuleData(builder.Configuration, "sample", "first", typeof(MigrationRunnerTests).Assembly);
        builder.Services.AddMySqlModuleData(builder.Configuration, "other", "second", typeof(MigrationRunnerTests).Assembly);
        using var host = builder.Build();

        await host.StartAsync(Cancellation);

        Assert.Equal(3L, await ScalarAsync(first, "SELECT COUNT(*) FROM dbup_history_sample"));
        Assert.Equal(3L, await ScalarAsync(second, "SELECT COUNT(*) FROM dbup_history_other"));
        var storage = host.Services.GetRequiredService<IStorageManager>();
        Assert.Equal(new MySqlConnectionStringBuilder(first).Database, await DatabaseOfSessionAsync(storage, "sample"));
        Assert.Equal(new MySqlConnectionStringBuilder(second).Database, await DatabaseOfSessionAsync(storage, "other"));
    }

    private static async Task<string> DatabaseOfSessionAsync(IStorageManager storage, string moduleId)
    {
        using var session = await storage.StartSessionAsync(moduleId);
        return (await session.QuerySingleAsync(new CurrentDatabaseQuery())).Name;
    }

    private static HostApplicationBuilder CreateBuilder(Dictionary<string, string?> settings)
    {
        var builder = Microsoft.Extensions.Hosting.Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Configuration.AddInMemoryCollection(settings);
        builder.Services.AddLogging();
        return builder;
    }

    private static Task RunAsync(string database) =>
        _runner.RunAsync("sample", database, typeof(MigrationRunnerTests).Assembly, Cancellation);

    private static async Task<object?> ScalarAsync(string database, string sql)
    {
        await using var connection = new MySqlConnection(database);
        await connection.OpenAsync(Cancellation);
        await using var command = new MySqlCommand(sql, connection);
        return await command.ExecuteScalarAsync(Cancellation);
    }

    private sealed class CountsItemsOnStart(string database) : IHostedService
    {
        public object? Seen { get; private set; }

        public async Task StartAsync(CancellationToken cancellationToken) => Seen = await ScalarAsync(database, "SELECT COUNT(*) FROM sample_items");

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
