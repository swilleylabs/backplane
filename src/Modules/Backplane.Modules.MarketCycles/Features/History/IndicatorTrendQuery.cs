using ElementSql.Interfaces;

namespace Backplane.Modules.MarketCycles.Features.History;

internal sealed record IndicatorTrendRow : QueryBase
{
    public required string Series { get; init; }
    public double LevelValue { get; init; }
}

/// <summary>Every indicator's value on the given days, oldest first.</summary>
internal sealed class IndicatorTrendQuery(IReadOnlyList<DateOnly> days) : IQuery<IndicatorTrendRow>
{
    public string QueryText => """
        SELECT i.Series, i.LevelValue
        FROM marketcycles_runs r
        INNER JOIN marketcycles_indicators i ON i.RunId = r.Id
        WHERE r.RunOn IN @Days
        ORDER BY r.RunOn
        """;

    public Dictionary<string, object> Parameters => new() { ["Days"] = days };
}
