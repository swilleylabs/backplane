using ElementSql.Interfaces;

namespace Backplane.Modules.MarketCycles.Features.DailyRun;

/// <summary>Deletes a day's run. Its indicators, strengths and picks go with it through their foreign keys.</summary>
internal sealed class DeleteRunQuery(DateOnly runOn) : IQuery
{
    public string QueryText => """
        DELETE FROM marketcycles_runs
        WHERE RunOn = @RunOn
        """;

    public Dictionary<string, object> Parameters => new() { ["RunOn"] = runOn };
}
