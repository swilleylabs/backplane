using Backplane.Modules.MarketCycles.Features.History;
using Backplane.Modules.MarketCycles.Tests.Support;
using ElementSql.Interfaces;

namespace Backplane.Modules.MarketCycles.Tests.Features.History;

[Trait("Category", "Integration")]
public sealed class LoadHistoryTests(MySqlFixture mysql)
{
    private static readonly DateOnly _monday = new(2026, 11, 16);

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task LoadAsync_WithoutRuns_ReturnsNoRunsYet()
    {
        var storage = await mysql.CreateStorageAsync(Cancellation);

        Assert.True(await new LoadHistory(storage).LoadAsync(null, HistoryRange.Default) is NoRunsYet);
    }

    [Fact]
    public async Task LoadAsync_ForADayBeforeTheFirstRun_SaysWhenRunsBegin()
    {
        var storage = await SeedWeekAsync();

        var result = await new LoadHistory(storage).LoadAsync(_monday.AddDays(-1), HistoryRange.Default);

        Assert.Equal(new BeforeFirstRun(_monday.AddDays(-1), _monday), result.Value);
    }

    [Fact]
    public async Task LoadAsync_WithoutADay_ReturnsTheLatestRunAndTheTrendUpToIt()
    {
        var storage = await SeedWeekAsync();

        var history = await LoadAsync(storage, null);

        Assert.Equal(_monday.AddDays(3), history.Run.RunOn);
        Assert.Equal([_monday, _monday.AddDays(1), _monday.AddDays(2), _monday.AddDays(3)], history.Trend.Select(t => t.RunOn));
        Assert.Equal(Seed.Autumn, history.Trend[^1].Blended);
        Assert.Equal([1, 2, 3, 4], Assert.Single(history.Indicators).Values);
        Assert.Equal((_monday.AddDays(2), null), (history.Adjacent.PreviousOn, history.Adjacent.NextOn));
    }

    [Fact]
    public async Task LoadAsync_ForAnEarlierDay_LeavesOutWhatCameLater()
    {
        var storage = await SeedWeekAsync();

        var history = await LoadAsync(storage, _monday.AddDays(1));

        Assert.Equal(_monday.AddDays(1), history.Run.RunOn);
        Assert.Equal(2, history.Trend.Count);
        Assert.Equal((_monday, _monday.AddDays(2)), (history.Adjacent.PreviousOn, history.Adjacent.NextOn));
    }

    [Fact]
    public async Task LoadAsync_ForADayWithoutARun_ReturnsTheRunBeforeIt()
    {
        var storage = await SeedWeekAsync();

        Assert.Equal(_monday.AddDays(3), (await LoadAsync(storage, _monday.AddDays(6))).Run.RunOn);
    }

    [Fact]
    public async Task LoadAsync_WithARange_StartsTheTrendThere()
    {
        var storage = await SeedWeekAsync();
        await Seed.RunAsync(storage, _monday.AddDays(-40), Seed.Summer, []);

        Assert.Equal(4, (await LoadAsync(storage, null, "30d")).Trend.Count);
        Assert.Equal(5, (await LoadAsync(storage, null, "90d")).Trend.Count);
    }

    [Fact]
    public async Task LoadAsync_WhenThePhaseCameBack_CountsOnlyTheCurrentStretch()
    {
        var storage = await SeedWeekAsync(); // Autumn, summer, autumn, autumn.

        Assert.Equal(_monday.AddDays(2), (await LoadAsync(storage, null)).PhaseSince);
        Assert.Equal(_monday, (await LoadAsync(storage, _monday)).PhaseSince);
    }

    [Fact]
    public async Task LoadAsync_ComparesPicksWithTheLastRunThatHasAny()
    {
        var storage = await SeedWeekAsync(); // The screen failed on Wednesday, so Thursday compares with Tuesday.

        var history = await LoadAsync(storage, null);

        Assert.Equal(
            [("CCC", _monday.AddDays(3), 1L, true), ("AAA", _monday, 3L, false)],
            history.Picks.Select(p => (p.Pick.Ticker, p.FirstSeenOn, p.Runs, p.IsNew)));
        Assert.Equal(["BBB"], history.DroppedPicks.Select(p => p.Ticker));
    }

    [Fact]
    public async Task LoadAsync_WhenTheScreenFailed_DoesNotCallEveryPickDropped()
    {
        var storage = await SeedWeekAsync();

        var history = await LoadAsync(storage, _monday.AddDays(2));

        Assert.Empty(history.Picks);
        Assert.Empty(history.DroppedPicks);
    }

    [Fact]
    public async Task LoadAsync_ShowsHowManyPlacesASectorMoved()
    {
        var storage = await SeedWeekAsync();

        var history = await LoadAsync(storage, null);

        Assert.Equal([("XLE", 1), ("XLK", -1)], history.Sectors.Select(s => (s.Now.Ticker, s.PlacesGained)));
    }

    [Fact]
    public async Task SeasonWidgetLoader_ComparesWithTheOldestRunInThePeriod()
    {
        var storage = await SeedWeekAsync();
        var loader = new SeasonWidgetLoader(Microsoft.Extensions.Options.Options.Create(new MarketCyclesOptions { Enabled = true }), storage);

        var data = await loader.LoadAsync(new SeasonWidgetSettings { CompareDays = 2 }, Cancellation);

        Assert.Equal(new SeasonReading(_monday.AddDays(3), Seed.Autumn, _monday.AddDays(2), new TrendPoint(_monday.AddDays(1), Seed.Summer)), data.Result.Value);
    }

    private async Task<IStorageManager> SeedWeekAsync()
    {
        var storage = await mysql.CreateStorageAsync(Cancellation);
        await Seed.RunAsync(storage, _monday, Seed.Autumn, ["AAA"], level: 1, energyLeads: false);
        await Seed.RunAsync(storage, _monday.AddDays(1), Seed.Summer, ["AAA", "BBB"], level: 2);
        await Seed.RunAsync(storage, _monday.AddDays(2), Seed.Autumn, null, level: 3);
        await Seed.RunAsync(storage, _monday.AddDays(3), Seed.Autumn, ["CCC", "AAA"], level: 4);
        return storage;
    }

    private static async Task<RunHistory> LoadAsync(IStorageManager storage, DateOnly? on, string range = "90d") =>
        await new LoadHistory(storage).LoadAsync(on, HistoryRange.Parse(range)) switch
        {
            RunHistory history => history,
            NoRunsYet or BeforeFirstRun => throw new InvalidOperationException("Expected a run."),
        };
}
