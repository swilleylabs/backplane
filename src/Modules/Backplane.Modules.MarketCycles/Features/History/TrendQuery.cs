using Backplane.Modules.MarketCycles.Data;
using ElementSql.Interfaces;

namespace Backplane.Modules.MarketCycles.Features.History;

/// <summary>One run's probabilities.</summary>
internal sealed record TrendRow : QueryBase
{
    public DateOnly RunOn { get; init; }
    public double BlendedEarly { get; init; }
    public double BlendedMid { get; init; }
    public double BlendedLate { get; init; }
    public double BlendedRecession { get; init; }
    public double MacroEarly { get; init; }
    public double MacroMid { get; init; }
    public double MacroLate { get; init; }
    public double MacroRecession { get; init; }
    public double MarketEarly { get; init; }
    public double MarketMid { get; init; }
    public double MarketLate { get; init; }
    public double MarketRecession { get; init; }

    public PhaseWeights Blended => new(BlendedEarly, BlendedMid, BlendedLate, BlendedRecession);

    public PhaseWeights Macro => new(MacroEarly, MacroMid, MacroLate, MacroRecession);

    public PhaseWeights Market => new(MarketEarly, MarketMid, MarketLate, MarketRecession);
}

/// <summary>The latest runs in a period, newest first.</summary>
internal sealed class TrendQuery(DateOnly from, DateOnly to) : IQuery<TrendRow>
{
    /// <summary>About 10 years of weekdays.</summary>
    private const int MaxRuns = 2600;

    public string QueryText => """
        SELECT RunOn,
            BlendedEarly, BlendedMid, BlendedLate, BlendedRecession,
            MacroEarly, MacroMid, MacroLate, MacroRecession,
            MarketEarly, MarketMid, MarketLate, MarketRecession
        FROM marketcycles_runs
        WHERE RunOn BETWEEN @From AND @To
        ORDER BY RunOn DESC
        LIMIT @Take
        """;

    public Dictionary<string, object> Parameters => new() { ["From"] = from, ["To"] = to, ["Take"] = MaxRuns };
}
