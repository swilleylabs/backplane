using Backplane.Modules.MarketCycles.Data;
using ElementSql.Interfaces;

namespace Backplane.Modules.MarketCycles.Features.History;

/// <summary>The latest run on or before a day.</summary>
internal sealed class RunAtQuery(DateOnly on) : IQuery<CycleRun>
{
    public string QueryText => """
        SELECT Id, RunOn, CompletedAtUtc, Phase, MacroWeight,
            BlendedEarly, BlendedMid, BlendedLate, BlendedRecession,
            MacroEarly, MacroMid, MacroLate, MacroRecession,
            MarketEarly, MarketMid, MarketLate, MarketRecession,
            ScreenStatus, MinDrawdown, UniverseCount, PricedCount, BeatenDownCount, QualityCount
        FROM marketcycles_runs
        WHERE RunOn <= @On
        ORDER BY RunOn DESC
        LIMIT 1
        """;

    public Dictionary<string, object> Parameters => new() { ["On"] = on };
}
