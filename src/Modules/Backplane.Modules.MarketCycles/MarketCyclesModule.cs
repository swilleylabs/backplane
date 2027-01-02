using Backplane.Abstractions;
using Backplane.Data.MySql;
using Backplane.Modules.MarketCycles.Features.DailyRun;
using Backplane.Modules.MarketCycles.Features.History;
using ElementSql.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Backplane.Modules.MarketCycles;

/// <summary>Estimates where the US economy is in the business cycle every weekday, and keeps each day's result.</summary>
public sealed class MarketCyclesModule : IDashboardModule
{
    internal const string ModuleId = "marketcycles";
    internal const string UserPolicy = "marketcycles.user";

    private bool _enabled;

    public string Id => ModuleId;

    public string DisplayName => "Market cycles";

    public IReadOnlyList<NavItem> Navigation => _enabled ? [new NavItem("Market cycles", "/marketcycles")] : [];

    public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<MarketCyclesOptions>()
            .BindConfiguration(MarketCyclesOptions.Section)
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddAuthorizationBuilder().AddPolicy(UserPolicy, policy => policy.RequireAuthenticatedUser());

        // A dashboard can list the widget while the module is off. The loader then explains that instead of failing to resolve.
        services.AddTransient(sp => new SeasonWidgetLoader(sp.GetRequiredService<IOptions<MarketCyclesOptions>>(), sp.GetService<IStorageManager>()));

        // What to register depends on these two, so they are read before options exist.
        var options = configuration.GetSection(MarketCyclesOptions.Section).Get<MarketCyclesOptions>() ?? new();
        _enabled = options.Enabled;
        if (!_enabled)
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
        services.AddTransient<LoadHistory>();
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
