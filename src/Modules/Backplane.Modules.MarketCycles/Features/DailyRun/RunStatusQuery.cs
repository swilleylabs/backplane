using ElementSql.Interfaces;

namespace Backplane.Modules.MarketCycles.Features.DailyRun;

internal sealed record RunStatus : QueryBase
{
    public required string ScreenStatus { get; init; }
}

internal sealed class RunStatusQuery(DateOnly runOn) : IQuery<RunStatus>
{
    public string QueryText => """
        SELECT ScreenStatus
        FROM marketcycles_runs
        WHERE RunOn = @RunOn
        """;

    public Dictionary<string, object> Parameters => new() { ["RunOn"] = runOn };
}
