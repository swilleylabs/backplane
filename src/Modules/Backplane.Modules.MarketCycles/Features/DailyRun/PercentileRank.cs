namespace Backplane.Modules.MarketCycles.Features.DailyRun;

internal static class PercentileRank
{
    /// <summary>
    /// Each value's rank as a share of the values that exist, from just above 0 to 1 for the highest. Ties share
    /// their average rank. A missing value stays missing.
    /// </summary>
    public static IReadOnlyList<double?> Of(IReadOnlyList<double?> values)
    {
        var known = values.OfType<double>().ToList();
        return [.. values.Select(value => value is { } v
            ? (known.Count(k => k < v) + ((known.Count(k => k == v) + 1) / 2.0)) / known.Count
            : (double?)null)];
    }
}
