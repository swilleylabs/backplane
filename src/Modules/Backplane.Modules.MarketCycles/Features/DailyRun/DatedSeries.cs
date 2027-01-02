namespace Backplane.Modules.MarketCycles.Features.DailyRun;

internal readonly record struct DatedValue(DateOnly Date, double Value);

/// <summary>Observations in date order: an economic series, or a ticker's adjusted daily closes.</summary>
internal sealed class DatedSeries
{
    public DatedSeries(IEnumerable<DatedValue> observations)
    {
        // A source can repeat its last date, such as a live price next to that day's close. The last one wins.
        Observations = [.. observations.Where(o => double.IsFinite(o.Value)).GroupBy(o => o.Date).Select(g => g.Last()).OrderBy(o => o.Date)];
    }

    public IReadOnlyList<DatedValue> Observations { get; }

    public int Count => Observations.Count;

    public DatedValue Last => Observations[^1];

    /// <summary>The value <paramref name="back"/> observations before the last one.</summary>
    public double FromEnd(int back) => Observations[^(back + 1)].Value;

    public IReadOnlyList<double> LastValues(int count) => [.. Observations.TakeLast(count).Select(o => o.Value)];

    public DatedSeries UpTo(DateOnly date) => new(Observations.Where(o => o.Date <= date));

    /// <summary>The latest value on or before a date, or null when the series starts later.</summary>
    public double? AsOf(DateOnly date)
    {
        for (var i = Count - 1; i >= 0; i--)
        {
            if (Observations[i].Date <= date)
            {
                return Observations[i].Value;
            }
        }

        return null;
    }
}
