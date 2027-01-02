using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Backplane.Modules.MarketCycles.Features.DailyRun;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry;
using OpenTelemetry.Trace;

namespace Backplane.Modules.MarketCycles.Tests.Features.DailyRun;

/// <summary>
/// FRED takes its key in the query string, and the host traces every request. This sends a real request to a local
/// server, because a stubbed handler would skip the part of HttpClient that records the trace.
/// </summary>
public sealed class FredKeyTracingTests
{
    private const string Key = "secret-fred-key";

    [Fact]
    public async Task GetSeriesAsync_TracedLikeTheHostDoes_LeavesTheKeyOut()
    {
        using var server = new TcpListener(IPAddress.Loopback, 0);
        server.Start();
        var answering = AnswerOnceAsync(server);
        var traces = new ConcurrentQueue<Activity>();
        using var tracing = Sdk.CreateTracerProviderBuilder()
            .AddHttpClientInstrumentation() // As in Backplane.ServiceDefaults.
            .AddProcessor(new RecordingProcessor(traces))
            .Build();
        await using var services = CreateServices((IPEndPoint)server.LocalEndpoint);

        await services.GetRequiredService<FredClient>().GetSeriesAsync("UNRATE", default, default, TestContext.Current.CancellationToken);
        var request = await answering;

        Assert.Contains(Key, request, StringComparison.Ordinal);
        var recorded = traces.Select(Describe).Where(trace => trace.Contains("fred/series/observations", StringComparison.Ordinal)).ToArray();
        Assert.NotEmpty(recorded);
        Assert.All(recorded, trace => Assert.DoesNotContain(Key, trace, StringComparison.Ordinal));
    }

    private static ServiceProvider CreateServices(IPEndPoint server)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Modules:MarketCycles:Enabled"] = "true",
            ["Modules:MarketCycles:FredApiKey"] = Key,
        }).Build();
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        new MarketCyclesModule().ConfigureServices(services, configuration);
        services.AddHttpClient(nameof(FredClient)).ConfigureHttpClient(client => client.BaseAddress = new Uri($"http://{server}/"));
        return services.BuildServiceProvider();
    }

    /// <summary>Everything an exporter could send: the name, the tags and the events with their tags.</summary>
    private static string Describe(Activity activity) => string.Join('\n',
        [activity.DisplayName, activity.StatusDescription, .. activity.TagObjects.Select(t => $"{t.Key}={t.Value}"), .. activity.Events.SelectMany(e => e.Tags.Select(t => $"{e.Name}.{t.Key}={t.Value}"))]);

    private static async Task<string> AnswerOnceAsync(TcpListener server)
    {
        using var connection = await server.AcceptTcpClientAsync(TestContext.Current.CancellationToken);
        await using var stream = connection.GetStream();
        using var reader = new StreamReader(stream);
        var request = await reader.ReadLineAsync(TestContext.Current.CancellationToken) ?? "";
        while (await reader.ReadLineAsync(TestContext.Current.CancellationToken) is { Length: > 0 })
        {
        }

        await stream.WriteAsync(Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: 19\r\nConnection: close\r\n\r\n{\"observations\":[]}"), TestContext.Current.CancellationToken);
        return request;
    }

    private sealed class RecordingProcessor(ConcurrentQueue<Activity> traces) : BaseProcessor<Activity>
    {
        public override void OnEnd(Activity data)
        {
            traces.Enqueue(data);
            TestContext.Current.TestOutputHelper?.WriteLine(Describe(data));
        }
    }
}
