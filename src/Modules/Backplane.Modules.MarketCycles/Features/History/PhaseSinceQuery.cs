using Backplane.Modules.MarketCycles.Data;
using ElementSql.Interfaces;

namespace Backplane.Modules.MarketCycles.Features.History;

internal sealed record PhaseSince : QueryBase
{
    public DateOnly Since { get; init; }
}

/// <summary>The first day of the unbroken stretch of runs with the same phase that ends with a run.</summary>
internal sealed class PhaseSinceQuery(CycleRun run) : IQuery<PhaseSince>
{
    public string QueryText => """
        SELECT MIN(r.RunOn) AS Since
        FROM marketcycles_runs r
        WHERE r.RunOn <= @RunOn
            AND NOT EXISTS (
                SELECT 1
                FROM marketcycles_runs other
                WHERE other.RunOn > r.RunOn AND other.RunOn <= @RunOn AND other.Phase <> @Phase)
            AND r.Phase = @Phase
        """;

    public Dictionary<string, object> Parameters => new() { ["RunOn"] = run.RunOn, ["Phase"] = run.Phase };
}
