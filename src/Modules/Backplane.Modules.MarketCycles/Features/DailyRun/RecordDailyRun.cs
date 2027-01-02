using Backplane.Modules.MarketCycles.Data;
using ElementSql.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Backplane.Modules.MarketCycles.Features.DailyRun;

internal sealed record Recorded(CyclePhase Phase, int Picks);

/// <summary>The cycle reading was saved, but the stock screen couldn't load its data.</summary>
internal sealed record RecordedWithoutScreen(CyclePhase Phase);

internal sealed record NotEnoughData(string Reason);

internal union RecordDailyRunResult(Recorded, RecordedWithoutScreen, NotEnoughData);

/// <summary>Reads the cycle for one day and stores the result, replacing an earlier run of the same day.</summary>
internal sealed class RecordDailyRun(IMarketData data, IStorageManager storage, IOptions<MarketCyclesOptions> options, TimeProvider time, ILogger<RecordDailyRun> logger)
{
    /// <summary>With fewer, a day's probabilities would jump because data is missing, not because the economy moved.</summary>
    public const int MinIndicators = 7;
    public const int MinSectors = 9;

    public async Task<RecordDailyRunResult> RunAsync(DateOnly runOn, CancellationToken cancellationToken)
    {
        var settings = options.Value;

        var indicators = await ReadIndicatorsAsync(runOn, cancellationToken);
        if (indicators.Count < MinIndicators)
        {
            return new NotEnoughData($"Only {indicators.Count} of {MacroRead.SeriesIds.Count} economic series could be read.");
        }

        var etfCloses = UpTo(runOn, await data.GetClosesAsync([.. Playbook.Sectors.Keys.Union(Playbook.Assets.Keys)], cancellationToken));
        var market = MarketRead.Read(etfCloses);
        if (market.Sectors.Count < MinSectors)
        {
            return new NotEnoughData($"Only {market.Sectors.Count} of {Playbook.Sectors.Count} sector ETFs have a year of prices.");
        }

        var macro = MacroRead.Probabilities(indicators);
        var blended = PhaseWeights.From(p => (settings.MacroWeight * macro[p]) + ((1 - settings.MacroWeight) * market.Probabilities[p]));
        var phase = blended.Leading;
        var screen = settings.ScreenStocks
            ? await ScreenAsync(runOn, phase, etfCloses, settings, cancellationToken)
            : new Screen(ScreenStatus.Off, 0, 0, 0, []);

        var run = new CycleRun
        {
            RunOn = runOn,
            CompletedAtUtc = time.GetUtcNow().UtcDateTime,
            Phase = phase.ToString(),
            MacroWeight = settings.MacroWeight,
            BlendedEarly = blended.Early,
            BlendedMid = blended.Mid,
            BlendedLate = blended.Late,
            BlendedRecession = blended.Recession,
            MacroEarly = macro.Early,
            MacroMid = macro.Mid,
            MacroLate = macro.Late,
            MacroRecession = macro.Recession,
            MarketEarly = market.Probabilities.Early,
            MarketMid = market.Probabilities.Mid,
            MarketLate = market.Probabilities.Late,
            MarketRecession = market.Probabilities.Recession,
            ScreenStatus = screen.Status.ToString(),
            MinDrawdown = settings.MinDrawdown,
            UniverseCount = screen.Universe,
            PricedCount = screen.Priced,
            BeatenDownCount = screen.BeatenDown,
            QualityCount = screen.Picks.Count,
        };
        await SaveAsync(run, indicators, market, screen.Picks);

        return screen.Status == ScreenStatus.Failed ? new RecordedWithoutScreen(phase) : new Recorded(phase, screen.Picks.Count);
    }

    private async Task<List<Indicator>> ReadIndicatorsAsync(DateOnly runOn, CancellationToken cancellationToken)
    {
        List<Indicator> indicators = [];
        foreach (var seriesId in MacroRead.SeriesIds)
        {
            try
            {
                // The rules look back 2 years at most. 4 leaves room for series that are published late.
                var series = await data.GetSeriesAsync(seriesId, runOn.AddYears(-4), runOn, cancellationToken);
                if (MacroRead.Read(seriesId, series) is { } indicator)
                {
                    indicators.Add(indicator);
                }
                else
                {
                    logger.LogWarning("The series {SeriesId} doesn't go back far enough to read", seriesId);
                }
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                // A missing series or two doesn't change the picture. The caller stops when there are too few.
                logger.LogWarning(ex, "Couldn't load the series {SeriesId}", seriesId);
            }
        }

        return indicators;
    }

    private async Task<Screen> ScreenAsync(DateOnly runOn, CyclePhase phase, Dictionary<string, DatedSeries> etfCloses, MarketCyclesOptions settings, CancellationToken cancellationToken)
    {
        try
        {
            var universe = await GetUniverseAsync(settings, cancellationToken);
            var closes = UpTo(runOn, await data.GetClosesAsync([.. universe.Select(m => m.Ticker)], cancellationToken));
            var priced = universe
                .Where(m => closes.ContainsKey(m.Ticker))
                .Select(m => (Member: m, Price: StockScreen.Measure(closes[m.Ticker])))
                .Where(s => s.Price is not null)
                .Select(s => (s.Member, Price: s.Price!)) // Not null: filtered above.
                .ToList();

            // Company figures are the slow part, so load them only for stocks that have fallen enough.
            var beatenDown = priced.Where(s => s.Price.Drawdown <= -settings.MinDrawdown).ToList();
            var fundamentals = await data.GetFundamentalsAsync([.. beatenDown.Select(s => s.Member.Ticker)], cancellationToken);
            var candidates = beatenDown
                .Where(s => fundamentals.ContainsKey(s.Member.Ticker))
                .Select(s => ToCandidate(s.Member, s.Price, fundamentals[s.Member.Ticker], etfCloses))
                .ToList();
            return new Screen(ScreenStatus.Completed, universe.Count, priced.Count, beatenDown.Count, StockScreen.Rank(candidates, phase));
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            // The cycle reading is worth keeping without the screen. The schedule tries the day again.
            logger.LogWarning(ex, "The stock screen for {RunOn} failed", runOn);
            return new Screen(ScreenStatus.Failed, 0, 0, 0, []);
        }
    }

    private async Task<IReadOnlyList<IndexMember>> GetUniverseAsync(MarketCyclesOptions settings, CancellationToken cancellationToken)
    {
        if (settings.Tickers.Count > 0)
        {
            return [.. settings.Tickers.Select(t => t.Trim().ToUpperInvariant()).Where(t => t.Length > 0).Distinct().Select(t => new IndexMember(t, null, null))];
        }

        List<IndexMember> members = [];
        foreach (var index in settings.Indexes.Count > 0 ? settings.Indexes : ["sp500"])
        {
            members.AddRange(await data.GetIndexMembersAsync(index, cancellationToken));
        }

        return [.. members.DistinctBy(m => m.Ticker)];
    }

    private static Candidate ToCandidate(IndexMember member, PriceMetrics price, Fundamentals fundamentals, Dictionary<string, DatedSeries> etfCloses)
    {
        var sectorEtf = Playbook.SectorEtf(member.Sector) ?? Playbook.SectorEtf(fundamentals.Sector);
        var sectorReturn = sectorEtf is not null && etfCloses.TryGetValue(sectorEtf, out var closes) ? StockScreen.YearReturn(closes) : 0;
        return new Candidate(member.Ticker, member.Name ?? fundamentals.Name, sectorEtf, price, price.Return12M - sectorReturn, fundamentals);
    }

    /// <summary>A late run can see prices from after its day. Leaving them out keeps each day's reading its own.</summary>
    private static Dictionary<string, DatedSeries> UpTo(DateOnly runOn, IReadOnlyDictionary<string, DatedSeries> closes) =>
        closes.Select(c => (Ticker: c.Key, Closes: c.Value.UpTo(runOn))).Where(c => c.Closes.Count > 0).ToDictionary(c => c.Ticker, c => c.Closes);

    private async Task SaveAsync(CycleRun run, List<Indicator> indicators, MarketReadResult market, IReadOnlyList<StockPick> picks)
    {
        using var tx = await storage.StartUnitOfWorkAsync(MarketCyclesModule.ModuleId);
        await tx.ExecuteAsync(new DeleteRunQuery(run.RunOn), tx);
        var runId = (await tx.InsertAsync(run)).Id;

        foreach (var indicator in indicators)
        {
            await tx.InsertAsync(ToEntity(runId, indicator));
        }

        foreach (var (kind, strengths) in new[] { (StrengthKind.Sector, market.Sectors), (StrengthKind.Asset, market.Assets) })
        {
            foreach (var (i, strength) in strengths.Index())
            {
                await tx.InsertAsync(ToEntity(runId, kind, i + 1, strength));
            }
        }

        foreach (var (i, pick) in picks.Index())
        {
            await tx.InsertAsync(ToEntity(runId, i + 1, pick));
        }

        tx.WasSuccessful = true;
    }

    private static CycleIndicator ToEntity(ulong runId, Indicator indicator) => new()
    {
        RunId = runId,
        Series = indicator.Series,
        Label = indicator.Label,
        LevelValue = indicator.Value,
        ChangeValue = indicator.Change,
        Display = indicator.Display,
        Reading = indicator.Reading,
        VotesEarly = indicator.Votes.Early,
        VotesMid = indicator.Votes.Mid,
        VotesLate = indicator.Votes.Late,
        VotesRecession = indicator.Votes.Recession,
        AsOf = indicator.AsOf,
    };

    private static CycleStrength ToEntity(ulong runId, StrengthKind kind, int place, Strength strength) => new()
    {
        RunId = runId,
        Kind = kind.ToString(),
        Ticker = strength.Ticker,
        Name = strength.Name,
        Place = place,
        Return1M = strength.Return1M,
        Return3M = strength.Return3M,
        Return6M = strength.Return6M,
        Return12M = strength.Return12M,
        Score = strength.Score,
    };

    private static CyclePick ToEntity(ulong runId, int place, StockPick pick)
    {
        var (candidate, figures) = (pick.Candidate, pick.Candidate.Fundamentals);
        return new CyclePick
        {
            RunId = runId,
            Place = place,
            Ticker = candidate.Ticker,
            Name = candidate.Name is { Length: > 200 } name ? name[..200] : candidate.Name ?? candidate.Ticker,
            SectorTicker = candidate.SectorEtf,
            Score = pick.Score,
            Quality = pick.Quality,
            Beaten = pick.Beaten,
            PhaseFit = pick.PhaseFit,
            Price = (decimal)candidate.Price.Price,
            Drawdown = candidate.Price.Drawdown,
            VersusSector = candidate.VersusSector,
            ReturnOnEquity = figures.ReturnOnEquity,
            OperatingMargin = figures.OperatingMargin,
            FreeCashFlowYield = StockScreen.FreeCashFlowYield(figures),
            DebtToEquity = figures.DebtToEquity,
            ForwardPe = figures.ForwardPe,
            MarketCap = (decimal?)figures.MarketCap,
            Flags = string.Join(", ", pick.Flags),
        };
    }

    private sealed record Screen(ScreenStatus Status, int Universe, int Priced, int BeatenDown, IReadOnlyList<StockPick> Picks);
}
