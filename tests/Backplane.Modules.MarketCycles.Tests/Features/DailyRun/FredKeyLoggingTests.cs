using System.Collections.Concurrent;
using System.Net;
using Backplane.Modules.MarketCycles.Features.DailyRun;
using Backplane.Modules.MarketCycles.Tests.Support;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Backplane.Modules.MarketCycles.Tests.Features.DailyRun;

/// <summary>FRED takes its key in the query string, so this checks the logs of the client as the module registers it.</summary>
public sealed class FredKeyLoggingTests
{
    private const string Key = "secret-fred-key";

    [Theory]
    [InlineData(HttpStatusCode.OK)]
    [InlineData(HttpStatusCode.BadRequest)]
    public async Task GetSeriesAsync_AtTraceLevel_LogsTheRequestWithoutTheKey(HttpStatusCode status)
    {
        using var logs = new RecordingLoggerProvider();
        Uri? requested = null;
        await using var services = CreateServices(logs, request =>
        {
            requested = request.RequestUri;
            return StubHandler.Text("""{"observations":[]}""", status);
        });

        await Record.ExceptionAsync(() => services.GetRequiredService<FredClient>().GetSeriesAsync("UNRATE", default, default, TestContext.Current.CancellationToken));

        Assert.Contains(Key, requested!.Query, StringComparison.Ordinal);
        Assert.Contains(logs.Messages, message => message.Contains("fred/series/observations", StringComparison.Ordinal));
        Assert.DoesNotContain(logs.Messages, message => message.Contains(Key, StringComparison.Ordinal));
    }

    private static ServiceProvider CreateServices(ILoggerProvider logs, Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Modules:MarketCycles:Enabled"] = "true",
            ["Modules:MarketCycles:FredApiKey"] = Key,
        }).Build();
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Trace).AddProvider(logs));
        new MarketCyclesModule().ConfigureServices(services, configuration);
        services.AddHttpClient(nameof(FredClient)).ConfigurePrimaryHttpMessageHandler(() => new StubHandler(respond));
        return services.BuildServiceProvider();
    }

    private sealed class RecordingLoggerProvider : ILoggerProvider, ILogger
    {
        public ConcurrentQueue<string> Messages { get; } = [];

        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
        {
            Messages.Enqueue(state.ToString() ?? "");
            return null;
        }

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Messages.Enqueue($"{formatter(state, exception)} {exception}");

        public void Dispose()
        {
        }
    }
}
