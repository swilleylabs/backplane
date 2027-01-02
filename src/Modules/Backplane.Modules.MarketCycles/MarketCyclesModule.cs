using Backplane.Abstractions;
using Backplane.Data.MySql;
using Backplane.Modules.MarketCycles.Features.DailyRun;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Backplane.Modules.MarketCycles;

/// <summary>Estimates where the US economy is in the business cycle every weekday, and keeps each day's result.</summary>
public sealed class MarketCyclesModule : IDashboardModule
{
    internal const string ModuleId = "marketcycles";

    public string Id => ModuleId;

    public string DisplayName => "Market cycles";

    public IReadOnlyList<NavItem> Navigation => [];

    public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<MarketCyclesOptions>()
            .BindConfiguration(MarketCyclesOptions.Section)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // What to register depends on these two, so they are read before options exist.
        var options = configuration.GetSection(MarketCyclesOptions.Section).Get<MarketCyclesOptions>() ?? new();
        if (!options.Enabled)
        {
            return;
        }

        services.AddMySqlModuleData(configuration, ModuleId, options.Connection, typeof(MarketCyclesModule).Assembly);
        services.TryAddSingleton(TimeProvider.System);
        AddSource<FredClient>(services, FredClient.BaseAddress);
        AddSource<YahooClient>(services, YahooClient.BaseAddress);
        AddSource<IndexMembersClient>(services, IndexMembersClient.BaseAddress);
        services.AddTransient<IMarketData, LiveMarketData>();
        services.AddTransient<RecordDailyRun>();
        services.AddHostedService<DailyRunService>();
    }

    private static void AddSource<TClient>(IServiceCollection services, Uri baseAddress)
        where TClient : class =>
        services.AddHttpClient<TClient>(client =>
            {
                client.BaseAddress = baseAddress;
                client.Timeout = TimeSpan.FromSeconds(60);
                client.MaxResponseContentBufferSize = 20 * 1024 * 1024;
                client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (compatible; Backplane/1.0)"); // Yahoo answers 429 to a bare product name.
            })
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { UseCookies = false }); // YahooClient sends its own cookie.
}
