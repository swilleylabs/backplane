using Backplane.Modules.MarketCycles.Data;
using ElementSql.Interfaces;

namespace Backplane.Modules.MarketCycles.Tests.Support;

internal static class Seed
{
    public static readonly PhaseWeights Summer = new(0.1, 0.6, 0.2, 0.1);
    public static readonly PhaseWeights Autumn = new(0.1, 0.2, 0.5, 0.2);

    /// <summary>Stores a run with one indicator, two sectors and the given picks. Null picks mean that the screen failed.</summary>
    public static async Task RunAsync(IStorageManager storage, DateOnly day, PhaseWeights estimate, string[]? picks, double level = 1, bool energyLeads = true)
    {
        using var tx = await storage.StartUnitOfWorkAsync(MarketCyclesModule.ModuleId);
        var run = await tx.InsertAsync(new CycleRun
        {
            RunOn = day,
            CompletedAtUtc = day.ToDateTime(new TimeOnly(22, 0), DateTimeKind.Utc),
            Phase = estimate.Leading.ToString(),
            MacroWeight = 0.6,
            BlendedEarly = estimate.Early,
            BlendedMid = estimate.Mid,
            BlendedLate = estimate.Late,
            BlendedRecession = estimate.Recession,
            MacroMid = 1,
            MarketLate = 1,
            ScreenStatus = (picks is null ? ScreenStatus.Failed : ScreenStatus.Completed).ToString(),
            MinDrawdown = 0.2,
        });
        await tx.InsertAsync(new CycleIndicator { RunId = run.Id, Series = "T10Y3M", Label = "Yield curve", LevelValue = level, Display = "shown", Reading = "read", VotesLate = 1, AsOf = day });
        await tx.InsertAsync(new CycleStrength { RunId = run.Id, Kind = "Sector", Ticker = "XLE", Name = "Energy", Place = energyLeads ? 1 : 2, Score = 0.1 });
        await tx.InsertAsync(new CycleStrength { RunId = run.Id, Kind = "Sector", Ticker = "XLK", Name = "Technology", Place = energyLeads ? 2 : 1, Score = 0.05 });
        foreach (var (i, ticker) in (picks ?? []).Index())
        {
            await tx.InsertAsync(new CyclePick { RunId = run.Id, Place = i + 1, Ticker = ticker, Name = ticker + " <Inc>", SectorTicker = "XLE", Flags = "" });
        }

        tx.WasSuccessful = true;
    }
}
