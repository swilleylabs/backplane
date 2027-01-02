using Backplane.Modules.MarketCycles.Data;

namespace Backplane.Modules.MarketCycles.Features.DailyRun;

/// <summary>
/// How strong one ETF has been. Returns are fractions, so 0.05 is 5%. Score is the average of the 3 and 6-month
/// returns, minus the benchmark's for sectors. Percentile is its rank in the group, up to 1 for the strongest.
/// </summary>
internal sealed record Strength(string Ticker, string Name, double Return1M, double Return3M, double Return6M, double Return12M, double Score, double Percentile);

internal sealed record MarketReadResult(PhaseWeights Probabilities, IReadOnlyList<Strength> Sectors, IReadOnlyList<Strength> Assets);

/// <summary>
/// The market side of the estimate: which sectors and asset classes lead, compared with the ones that tend to
/// lead and lag in each phase.
/// </summary>
internal static class MarketRead
{
    private const double SectorWeight = 0.7;
    private const double SoftmaxTemperature = 0.25;

    // Trading days in 1, 3, 6 and 12 months.
    private const int Month = 21;
    private const int Quarter = 63;
    private const int HalfYear = 126;
    private const int Year = 252;

    public static MarketReadResult Read(IReadOnlyDictionary<string, DatedSeries> closes)
    {
        var aligned = Align(closes);
        var sectors = Measure(aligned, Playbook.Sectors, Playbook.Benchmark);
        var assets = Measure(aligned, Playbook.Assets, benchmark: null);

        var scores = PhaseWeights.From(phase =>
            (SectorWeight * LeadMinusLag(sectors, t => Playbook.SectorRole(phase, t)))
            + ((1 - SectorWeight) * LeadMinusLag(assets, t => Playbook.AssetRole(phase, t))));
        return new MarketReadResult(Softmax(scores), sectors, assets);
    }

    /// <summary>Puts every ticker on the same trading days and carries the last close over a gap. Drops tickers with under a year of prices.</summary>
    private static Dictionary<string, double[]> Align(IReadOnlyDictionary<string, DatedSeries> closes)
    {
        var tickers = Playbook.Sectors.Keys.Concat(Playbook.Assets.Keys).Where(closes.ContainsKey).ToList();
        var days = tickers.SelectMany(t => closes[t].Observations).Select(o => o.Date).Distinct().Order().TakeLast(Year + 1).ToList();
        return days.Count <= Year
            ? []
            : tickers
                .Where(t => closes[t].AsOf(days[0]) is not null)
                .ToDictionary(t => t, t => days.Select(d => closes[t].AsOf(d)!.Value).ToArray()); // Not null: the first day has a value.
    }

    private static List<Strength> Measure(Dictionary<string, double[]> closes, IReadOnlyDictionary<string, string> names, string? benchmark)
    {
        if (benchmark is not null && !closes.ContainsKey(benchmark))
        {
            return [];
        }

        var benchmarkScore = benchmark is null ? 0 : Blend(closes[benchmark]);
        var tickers = names.Keys.Where(closes.ContainsKey).ToList();
        var scores = tickers.Select(t => Blend(closes[t]) - benchmarkScore).ToList();
        var percentiles = PercentileRank.Of([.. scores.Select(s => (double?)s)]);
        return [.. tickers
            .Select((ticker, i) => new Strength(
                ticker,
                names[ticker],
                Return(closes[ticker], Month),
                Return(closes[ticker], Quarter),
                Return(closes[ticker], HalfYear),
                Return(closes[ticker], Year),
                scores[i],
                percentiles[i] ?? 0.5))
            .OrderByDescending(s => s.Score)];
    }

    private static double Blend(double[] closes) => (0.5 * Return(closes, Quarter)) + (0.5 * Return(closes, HalfYear));

    private static double Return(double[] closes, int days) => (closes[^1] / closes[^(days + 1)]) - 1;

    private static double LeadMinusLag(List<Strength> group, Func<string, PlaybookRole> roleOf) =>
        AveragePercentile(group, roleOf, PlaybookRole.Leads) - AveragePercentile(group, roleOf, PlaybookRole.Lags);

    private static double AveragePercentile(List<Strength> group, Func<string, PlaybookRole> roleOf, PlaybookRole role) =>
        group.Where(s => roleOf(s.Ticker) == role).Select(s => s.Percentile).DefaultIfEmpty(0.5).Average();

    private static PhaseWeights Softmax(PhaseWeights scores) =>
        PhaseWeights.From(p => Math.Exp(scores[p] / SoftmaxTemperature)).Normalized();
}
