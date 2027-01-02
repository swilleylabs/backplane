using ElementSql.Interfaces;

namespace Backplane.Modules.MarketCycles.Features.History;

internal sealed record AdjacentRuns : QueryBase
{
    public DateOnly? PreviousOn { get; init; }
    public DateOnly? NextOn { get; init; }

    /// <summary>The run before this one that has stock picks to compare with.</summary>
    public ulong? PreviousScreenedId { get; init; }
}

internal sealed class AdjacentRunsQuery(DateOnly runOn) : IQuery<AdjacentRuns>
{
    public string QueryText => """
        SELECT
            (SELECT MAX(RunOn) FROM marketcycles_runs WHERE RunOn < @RunOn) AS PreviousOn,
            (SELECT MIN(RunOn) FROM marketcycles_runs WHERE RunOn > @RunOn) AS NextOn,
            (SELECT Id
                FROM marketcycles_runs
                WHERE RunOn < @RunOn AND ScreenStatus = 'Completed'
                ORDER BY RunOn DESC
                LIMIT 1) AS PreviousScreenedId
        """;

    public Dictionary<string, object> Parameters => new() { ["RunOn"] = runOn };
}
