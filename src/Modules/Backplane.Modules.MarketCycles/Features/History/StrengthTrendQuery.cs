using ElementSql.Interfaces;

namespace Backplane.Modules.MarketCycles.Features.History;

internal sealed record StrengthTrendRow : QueryBase
{
    public required string Kind { get; init; }
    public required string Ticker { get; init; }
    public int Place { get; init; }
    public double Score { get; init; }
}

/// <summary>Every sector's and asset's strength on the given days, oldest first.</summary>
internal sealed class StrengthTrendQuery(IReadOnlyList<DateOnly> days) : IQuery<StrengthTrendRow>
{
    public string QueryText => """
        SELECT s.Kind, s.Ticker, s.Place, s.Score
        FROM marketcycles_runs r
        INNER JOIN marketcycles_strengths s ON s.RunId = r.Id
        WHERE r.RunOn IN @Days
        ORDER BY r.RunOn
        """;

    public Dictionary<string, object> Parameters => new() { ["Days"] = days };
}
