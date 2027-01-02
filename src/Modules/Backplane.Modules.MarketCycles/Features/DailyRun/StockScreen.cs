using Backplane.Modules.MarketCycles.Data;

namespace Backplane.Modules.MarketCycles.Features.DailyRun;

internal sealed record IndexMember(string Ticker, string? Name, string? Sector);

/// <summary>Company figures as Yahoo reports them. Ratios are fractions, except debt to equity, which is a percentage.</summary>
internal sealed record Fundamentals
{
    public string? Name { get; init; }
    public string? Sector { get; init; }
    public double? MarketCap { get; init; }
    public double? ReturnOnEquity { get; init; }
    public double? GrossMargin { get; init; }
    public double? OperatingMargin { get; init; }
    public double? ProfitMargin { get; init; }
    public double? DebtToEquity { get; init; }
    public double? CurrentRatio { get; init; }
    public double? FreeCashFlow { get; init; }
    public double? RevenueGrowth { get; init; }
    public double? EarningsGrowth { get; init; }
    public double? ForwardPe { get; init; }
    public double? EvToEbitda { get; init; }
}

/// <summary>Drawdown is how far the price is below its 52-week high, as a negative fraction.</summary>
internal sealed record PriceMetrics(double Price, double Drawdown, double Return12M, double FromAverage200, double Above20DayLow);

internal sealed record Candidate(string Ticker, string? Name, string? SectorEtf, PriceMetrics Price, double VersusSector, Fundamentals Fundamentals);

internal sealed record StockPick(Candidate Candidate, double Score, double Quality, double Beaten, double PhaseFit, IReadOnlyList<string> Flags);

/// <summary>
/// Finds financially strong companies whose stock has fallen: hard quality gates first, then a score from
/// percentile ranks within each sector, so a bank isn't judged on software margins.
/// </summary>
internal static class StockScreen
{
    private const double MinMarketCap = 2e9;
    private const double MinReturnOnEquity = 0.10;
    private const double MaxDebtToEquity = 150;
    private const double MinCurrentRatio = 1;
    private const double QualityWeight = 0.45;
    private const double BeatenWeight = 0.45;
    private const double PhaseFitWeight = 0.10;
    private const double FlagPenalty = 0.08;
    private const int MinPriceDays = 210;
    private const int MinSectorSize = 5;
    private const int Year = 252;

    /// <summary>Measures a stock's price. Null when it has traded for too short a time.</summary>
    public static PriceMetrics? Measure(DatedSeries closes)
    {
        if (closes.Count < MinPriceDays)
        {
            return null;
        }

        var price = closes.Last.Value;
        return new PriceMetrics(
            price,
            (price / closes.LastValues(Year).Max()) - 1,
            YearReturn(closes),
            (price / closes.LastValues(200).Average()) - 1,
            (price / closes.LastValues(20).Min()) - 1);
    }

    /// <summary>The 12-month return, or the return since the first close when there is less history.</summary>
    public static double YearReturn(DatedSeries closes) => (closes.Last.Value / closes.FromEnd(Math.Min(Year, closes.Count - 1))) - 1;

    /// <summary>Drops the companies that fail a quality gate and ranks the rest, best first.</summary>
    public static IReadOnlyList<StockPick> Rank(IReadOnlyList<Candidate> candidates, CyclePhase phase)
    {
        var passed = candidates.Where(c => PassesQuality(c.Fundamentals, Playbook.IsBalanceSheetExempt(c.SectorEtf))).ToList();

        var quality = Average(
            SectorRank(passed, c => c.Fundamentals.ReturnOnEquity),
            SectorRank(passed, c => c.Fundamentals.OperatingMargin),
            SectorRank(passed, c => c.Fundamentals.GrossMargin),
            SectorRank(passed, c => FreeCashFlowYield(c.Fundamentals)),
            SectorRank(passed, c => -c.Fundamentals.DebtToEquity),
            SectorRank(passed, c => c.Fundamentals.CurrentRatio));
        var beaten = Average(
            SectorRank(passed, c => -c.Price.Drawdown),
            SectorRank(passed, c => -c.VersusSector),
            SectorRank(passed, c => -c.Price.FromAverage200),
            SectorRank(passed, c => -Positive(c.Fundamentals.ForwardPe)),
            SectorRank(passed, c => -Positive(c.Fundamentals.EvToEbitda)));

        return [.. passed
            .Select((candidate, i) =>
            {
                var fit = Playbook.SectorRole(phase, candidate.SectorEtf) switch
                {
                    PlaybookRole.Leads => 1,
                    PlaybookRole.Lags => 0,
                    _ => 0.5,
                };
                var flags = Flags(candidate);
                var score = (QualityWeight * quality[i]) + (BeatenWeight * beaten[i]) + (PhaseFitWeight * fit) - (FlagPenalty * flags.Count);
                return new StockPick(candidate, score, quality[i], beaten[i], fit, flags);
            })
            .OrderByDescending(p => p.Score)
            .ThenBy(p => p.Candidate.Ticker, StringComparer.Ordinal)];
    }

    public static double? FreeCashFlowYield(Fundamentals f) => f.MarketCap > 0 ? f.FreeCashFlow / f.MarketCap : null;

    /// <summary>A missing required figure fails its gate. Missing debt and current ratios don't.</summary>
    private static bool PassesQuality(Fundamentals f, bool balanceSheetExempt)
    {
        if (!(f.MarketCap >= MinMarketCap && f.ReturnOnEquity >= MinReturnOnEquity))
        {
            return false;
        }

        // Yahoo often has no cash flow or operating margin for financials, so a profit is enough for them.
        return (balanceSheetExempt && f.ProfitMargin > 0)
            || (f.FreeCashFlow > 0
                && f.OperatingMargin > 0
                && (balanceSheetExempt || f.DebtToEquity is null or <= MaxDebtToEquity)
                && (balanceSheetExempt || f.CurrentRatio is null or >= MinCurrentRatio));
    }

    /// <summary>Signs that the price may be falling for a good reason. Each one lowers the score.</summary>
    private static List<string> Flags(Candidate c)
    {
        List<string> flags = [];
        if (c.Fundamentals.RevenueGrowth < -0.05)
        {
            flags.Add("shrinking revenue");
        }

        if (c.Fundamentals.EarningsGrowth < -0.30)
        {
            flags.Add("earnings collapsing");
        }

        if (c.Price.Above20DayLow < 0.02 && c.Price.FromAverage200 < -0.15)
        {
            flags.Add("still making lows");
        }

        return flags;
    }

    /// <summary>Ranks within the sector, or among all stocks when the sector has too few. Missing figures count as average.</summary>
    private static double[] SectorRank(List<Candidate> stocks, Func<Candidate, double?> figure)
    {
        var values = stocks.Select(figure).ToList();
        var overall = PercentileRank.Of(values);
        var ranks = overall.Select(r => r ?? 0.5).ToArray();
        foreach (var sector in stocks.Select((stock, i) => (stock.SectorEtf, Index: i)).Where(s => s.SectorEtf is not null).GroupBy(s => s.SectorEtf))
        {
            var members = sector.Select(s => s.Index).ToList();
            if (members.Count < MinSectorSize)
            {
                continue;
            }

            var inSector = PercentileRank.Of([.. members.Select(i => values[i])]);
            for (var i = 0; i < members.Count; i++)
            {
                ranks[members[i]] = inSector[i] ?? 0.5;
            }
        }

        return ranks;
    }

    private static double[] Average(params double[][] ranks) =>
        [.. Enumerable.Range(0, ranks[0].Length).Select(i => ranks.Average(r => r[i]))];

    private static double? Positive(double? value) => value > 0 ? value : null;
}
