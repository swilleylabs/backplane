using Backplane.Modules.MarketCycles.Data;
using ElementSql.Interfaces;

namespace Backplane.Modules.MarketCycles.Features.History;

internal sealed record PickHistory : QueryBase
{
    public required string Ticker { get; init; }
    public DateOnly FirstSeenOn { get; init; }
    public long Runs { get; init; }
}

/// <summary>For each stock a run picked: when it was first picked and how often up to that run.</summary>
internal sealed class PickHistoryQuery(CycleRun run) : IQuery<PickHistory>
{
    public string QueryText => """
        SELECT p.Ticker, MIN(r.RunOn) AS FirstSeenOn, COUNT(*) AS Runs
        FROM marketcycles_picks latest
        INNER JOIN marketcycles_picks p ON p.Ticker = latest.Ticker
        INNER JOIN marketcycles_runs r ON r.Id = p.RunId
        WHERE latest.RunId = @RunId AND r.RunOn <= @RunOn
        GROUP BY p.Ticker
        """;

    public Dictionary<string, object> Parameters => new() { ["RunId"] = run.Id, ["RunOn"] = run.RunOn };
}
