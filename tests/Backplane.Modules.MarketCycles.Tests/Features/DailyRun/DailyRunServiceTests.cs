using System.Threading.Channels;
using Backplane.Modules.MarketCycles.Data;
using Backplane.Modules.MarketCycles.Features.DailyRun;
using Backplane.Modules.MarketCycles.Tests.Support;
using ElementSql.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace Backplane.Modules.MarketCycles.Tests.Features.DailyRun;

[Trait("Category", "Integration")]
public sealed class DailyRunServiceTests(MySqlFixture mysql)
{
    private static readonly DateTimeOffset _fridayEvening = new(2026, 11, 20, 18, 0, 0, TimeSpan.FromHours(-5));
    private readonly FakeMarketData _data = new();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Service_CatchesUpTheLatestDayThenRunsOnTheNextWeekday()
    {
        var storage = await mysql.CreateStorageAsync(Cancellation);
        var time = new SignalingTimeProvider(_fridayEvening.AddDays(1)); // Saturday: Friday's run was missed.
        using var service = Create(storage, time);
        await service.StartAsync(Cancellation);
        await time.NextDelayAsync(Cancellation);
        Assert.Equal([new DateOnly(2026, 11, 20)], (await storage.AllAsync<CycleRun>()).Select(r => r.RunOn));

        time.Advance(TimeSpan.FromDays(2)); // Monday evening.
        await time.NextDelayAsync(Cancellation);

        Assert.Equal([new DateOnly(2026, 11, 20), new DateOnly(2026, 11, 23)], (await storage.AllAsync<CycleRun>()).Select(r => r.RunOn));
        await service.StopAsync(Cancellation);
    }

    [Fact]
    public async Task Service_AfterARestart_DoesNotRepeatAFinishedDay()
    {
        var storage = await mysql.CreateStorageAsync(Cancellation);
        await RunUntilIdleAsync(storage);
        var first = Assert.Single(await storage.AllAsync<CycleRun>());

        await RunUntilIdleAsync(storage);

        Assert.Equal(first.Id, Assert.Single(await storage.AllAsync<CycleRun>()).Id);
    }

    [Fact]
    public async Task Service_WhenTheScreenFails_TriesTheDayAgain()
    {
        var storage = await mysql.CreateStorageAsync(Cancellation);
        _data.IndexListFails = true;
        var time = new SignalingTimeProvider(_fridayEvening);
        using var service = Create(storage, time);
        await service.StartAsync(Cancellation);
        Assert.Equal(DailyRunService.RetryDelay, await time.NextDelayAsync(Cancellation));

        _data.IndexListFails = false;
        time.Advance(DailyRunService.RetryDelay);
        await time.NextDelayAsync(Cancellation);

        Assert.Equal("Completed", Assert.Single(await storage.AllAsync<CycleRun>()).ScreenStatus);
        await service.StopAsync(Cancellation);
    }

    private async Task RunUntilIdleAsync(IStorageManager storage)
    {
        var time = new SignalingTimeProvider(_fridayEvening);
        using var service = Create(storage, time);
        await service.StartAsync(Cancellation);
        await time.NextDelayAsync(Cancellation);
        await service.StopAsync(Cancellation);
    }

    private DailyRunService Create(IStorageManager storage, TimeProvider time)
    {
        var options = Options.Create(new MarketCyclesOptions { MinDrawdown = 0.10 });
        var services = new ServiceCollection();
        services.AddSingleton<ILogger<RecordDailyRun>>(NullLogger<RecordDailyRun>.Instance);
        services.AddSingleton<IMarketData>(_data);
        services.AddSingleton(storage);
        services.AddSingleton<IOptions<MarketCyclesOptions>>(options);
        services.AddSingleton(time);
        services.AddTransient<RecordDailyRun>();
        return new DailyRunService(services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(), storage, options, time, NullLogger<DailyRunService>.Instance);
    }

    /// <summary>A fake clock that reports each delay the service starts, which is when it has finished its work.</summary>
    private sealed class SignalingTimeProvider(DateTimeOffset start) : FakeTimeProvider(start)
    {
        private readonly Channel<TimeSpan> _delays = Channel.CreateUnbounded<TimeSpan>();

        public ValueTask<TimeSpan> NextDelayAsync(CancellationToken cancellationToken) => _delays.Reader.ReadAsync(cancellationToken);

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = base.CreateTimer(callback, state, dueTime, period);
            _delays.Writer.TryWrite(dueTime);
            return timer;
        }
    }
}
