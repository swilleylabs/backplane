using Backplane.Modules.MarketCycles.Data;
using ElementSql;
using ElementSql.Interfaces;

namespace Backplane.Modules.MarketCycles.Features.History;

/// <summary>A run with what changed up to it. Trend is oldest first and ends with the run itself.</summary>
internal sealed record RunHistory(
    CycleRun Run,
    AdjacentRuns Adjacent,
    DateOnly PhaseSince,
    IReadOnlyList<TrendRow> Trend,
    IReadOnlyList<IndicatorHistory> Indicators,
    IReadOnlyList<StrengthHistory> Sectors,
    IReadOnlyList<StrengthHistory> Assets,
    IReadOnlyList<PickRow> Picks,
    IReadOnlyList<CyclePick> DroppedPicks);

internal sealed record IndicatorHistory(CycleIndicator Now, IReadOnlyList<double> Values);

/// <summary>PlacesGained is how many places it moved up since the period began. Negative is down.</summary>
internal sealed record StrengthHistory(CycleStrength Now, int PlacesGained, IReadOnlyList<double> Scores);

internal sealed record PickRow(CyclePick Pick, DateOnly FirstSeenOn, long Runs, bool IsNew);

internal sealed record NoRunsYet;

/// <summary>The day asked for is before the first run.</summary>
internal sealed record BeforeFirstRun(DateOnly Day, DateOnly FirstRunOn);

internal union LoadHistoryResult(RunHistory, NoRunsYet, BeforeFirstRun);

/// <summary>Loads the run of a day, or the latest one, and how things moved in the period before it.</summary>
/// <remarks>It takes no cancellation token because ElementSql's methods don't accept one.</remarks>
internal sealed class LoadHistory(IStorageManager storage)
{
    private const int SparklinePoints = 60;

    public async Task<LoadHistoryResult> LoadAsync(DateOnly? on, HistoryRange range)
    {
        using var session = await storage.StartSessionAsync(MarketCyclesModule.ModuleId);
        if (await session.QuerySingleOrDefaultAsync(new RunAtQuery(on ?? DateOnly.MaxValue)) is not { } run)
        {
            return on is { } day && (await session.QuerySingleAsync(new AdjacentRunsQuery(day))).NextOn is { } first
                ? new BeforeFirstRun(day, first)
                : new NoRunsYet();
        }

        var adjacent = await session.QuerySingleAsync(new AdjacentRunsQuery(run.RunOn));
        var phaseSince = await session.QuerySingleAsync(new PhaseSinceQuery(run));
        IReadOnlyList<TrendRow> trend = [.. (await session.QueryAsync(new TrendQuery(range.From(run.RunOn), run.RunOn))).Reverse()];

        var days = Sampling.Thin([.. trend.Select(t => t.RunOn)], SparklinePoints);
        var indicatorTrend = (await session.QueryAsync(new IndicatorTrendQuery(days))).ToLookup(i => i.Series, i => i.LevelValue);
        var strengthTrend = (await session.QueryAsync(new StrengthTrendQuery(days))).ToLookup(s => (s.Kind, s.Ticker));

        var indicators = await session.WhereAsync<CycleIndicator>(i => i.RunId == run.Id);
        var strengths = (await session.WhereAsync<CycleStrength>(s => s.RunId == run.Id))
            .OrderBy(s => s.Place)
            .Select(s => ToHistory(s, [.. strengthTrend[(s.Kind, s.Ticker)]]))
            .ToLookup(s => s.Now.Kind);

        var (picks, dropped) = await LoadPicksAsync(session, run, adjacent);
        return new RunHistory(
            run,
            adjacent,
            phaseSince.Since,
            trend,
            [.. indicators.OrderBy(i => i.Id).Select(i => new IndicatorHistory(i, [.. indicatorTrend[i.Series]]))],
            [.. strengths[nameof(StrengthKind.Sector)]],
            [.. strengths[nameof(StrengthKind.Asset)]],
            picks,
            dropped);
    }

    private static async Task<(IReadOnlyList<PickRow> Picks, IReadOnlyList<CyclePick> Dropped)> LoadPicksAsync(IConnectionContext session, CycleRun run, AdjacentRuns adjacent)
    {
        if (run.ScreenStatus != nameof(ScreenStatus.Completed))
        {
            return ([], []); // Without a screen, every earlier pick would look dropped.
        }

        var picks = (await session.WhereAsync<CyclePick>(p => p.RunId == run.Id)).OrderBy(p => p.Place).ToList();
        var history = (await session.QueryAsync(new PickHistoryQuery(run))).ToDictionary(h => h.Ticker);
        if (adjacent.PreviousScreenedId is not { } previousId)
        {
            return ([.. picks.Select(p => new PickRow(p, run.RunOn, 1, false))], []);
        }

        var previous = (await session.WhereAsync<CyclePick>(p => p.RunId == previousId)).OrderBy(p => p.Place).ToList();
        var previousTickers = previous.Select(p => p.Ticker).ToHashSet();
        var tickers = picks.Select(p => p.Ticker).ToHashSet();
        return (
            [.. picks.Select(p => new PickRow(p, history[p.Ticker].FirstSeenOn, history[p.Ticker].Runs, !previousTickers.Contains(p.Ticker)))],
            [.. previous.Where(p => !tickers.Contains(p.Ticker))]);
    }

    private static StrengthHistory ToHistory(CycleStrength now, IReadOnlyList<StrengthTrendRow> trend) =>
        new(now, trend.Count > 0 ? trend[0].Place - now.Place : 0, [.. trend.Select(t => t.Score)]);
}
