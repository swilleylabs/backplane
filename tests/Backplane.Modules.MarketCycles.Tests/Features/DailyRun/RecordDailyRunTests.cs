using Backplane.Modules.MarketCycles.Data;
using Backplane.Modules.MarketCycles.Features.DailyRun;
using Backplane.Modules.MarketCycles.Tests.Support;
using ElementSql.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace Backplane.Modules.MarketCycles.Tests.Features.DailyRun;

[Trait("Category", "Integration")]
public sealed class RecordDailyRunTests(MySqlFixture mysql)
{
    private static readonly MarketCyclesOptions _options = new() { MinDrawdown = 0.10 };
    private readonly FakeMarketData _data = new();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task RunAsync_StoresTheWholeReading()
    {
        var storage = await mysql.CreateStorageAsync(Cancellation);

        var result = await Create(storage).RunAsync(ReferenceRun.Date, Cancellation);

        Assert.True(result is Recorded { Phase: CyclePhase.Late, Picks: 10 });
        var run = Assert.Single(await storage.AllAsync<CycleRun>());
        Assert.Equal((ReferenceRun.Date, "Late", "Completed", 48, 48, 30, 10), (run.RunOn, run.Phase, run.ScreenStatus, run.UniverseCount, run.PricedCount, run.BeatenDownCount, run.QualityCount));
        Assert.Equal(ReferenceRun.Instance.Expected.GetProperty("final").GetProperty("Late").GetDouble(), run.BlendedLate, 9);
        Assert.Equal(9, (await storage.AllAsync<CycleIndicator>()).Count);
        Assert.Equal(19, (await storage.AllAsync<CycleStrength>()).Count);
        var picks = await storage.AllAsync<CyclePick>();
        Assert.Equal(Enumerable.Range(1, 10), picks.Select(p => p.Place));
        Assert.Equal(ReferenceRun.Instance.Expected.GetProperty("picks")[0].GetProperty("price").GetDecimal(), picks[0].Price);
    }

    [Fact]
    public async Task RunAsync_OnAnotherDay_KeepsBothDays()
    {
        var storage = await mysql.CreateStorageAsync(Cancellation);
        await Create(storage).RunAsync(ReferenceRun.Date.AddDays(-1), Cancellation);

        await Create(storage).RunAsync(ReferenceRun.Date, Cancellation);

        Assert.Equal([ReferenceRun.Date.AddDays(-1), ReferenceRun.Date], (await storage.AllAsync<CycleRun>()).Select(r => r.RunOn));
    }

    [Fact]
    public async Task RunAsync_ForAnEarlierDay_IgnoresLaterPrices()
    {
        var storage = await mysql.CreateStorageAsync(Cancellation);

        await Create(storage).RunAsync(ReferenceRun.Date.AddDays(-7), Cancellation);
        await Create(storage).RunAsync(ReferenceRun.Date, Cancellation);

        var benchmark = (await storage.AllAsync<CycleStrength>()).Where(s => s.Ticker == "SPY").Select(s => s.Return1M).ToList();
        Assert.NotEqual(benchmark[0], benchmark[1]);
    }

    [Fact]
    public async Task RunAsync_ForTheSameDayAgain_ReplacesItAndItsRows()
    {
        var storage = await mysql.CreateStorageAsync(Cancellation);
        await Create(storage).RunAsync(ReferenceRun.Date, Cancellation);

        await Create(storage).RunAsync(ReferenceRun.Date, Cancellation);

        var run = Assert.Single(await storage.AllAsync<CycleRun>());
        Assert.Equal(9, (await storage.AllAsync<CycleIndicator>()).Count);
        Assert.All(await storage.AllAsync<CyclePick>(), pick => Assert.Equal(run.Id, pick.RunId));
    }

    [Fact]
    public async Task RunAsync_WhenTheScreenFails_StillStoresTheCycleReading()
    {
        var storage = await mysql.CreateStorageAsync(Cancellation);
        _data.IndexListFails = true;

        var result = await Create(storage).RunAsync(ReferenceRun.Date, Cancellation);

        Assert.True(result is RecordedWithoutScreen { Phase: CyclePhase.Late });
        Assert.Equal("Failed", Assert.Single(await storage.AllAsync<CycleRun>()).ScreenStatus);
        Assert.Empty(await storage.AllAsync<CyclePick>());
    }

    [Fact]
    public async Task RunAsync_WithScreenTurnedOff_DoesNotLoadStocks()
    {
        var storage = await mysql.CreateStorageAsync(Cancellation);

        var result = await Create(storage, _options with { ScreenStocks = false }).RunAsync(ReferenceRun.Date, Cancellation);

        Assert.True(result is Recorded { Picks: 0 });
        Assert.Equal("Off", Assert.Single(await storage.AllAsync<CycleRun>()).ScreenStatus);
        Assert.Equal(0, _data.IndexListCalls);
    }

    [Fact]
    public async Task RunAsync_WithTooFewSeries_StoresNothing()
    {
        var storage = await mysql.CreateStorageAsync(Cancellation);
        _data.FailingSeries.UnionWith(["UNRATE", "ICSA", "PERMIT"]);

        var result = await Create(storage).RunAsync(ReferenceRun.Date, Cancellation);

        Assert.True(result is NotEnoughData { Reason: "Only 6 of 9 economic series could be read." });
        Assert.Empty(await storage.AllAsync<CycleRun>());
    }

    private RecordDailyRun Create(IStorageManager storage, MarketCyclesOptions? options = null) =>
        new(_data, storage, Options.Create(options ?? _options), new FakeTimeProvider(new DateTimeOffset(2026, 11, 20, 23, 0, 0, TimeSpan.Zero)), NullLogger<RecordDailyRun>.Instance);
}
