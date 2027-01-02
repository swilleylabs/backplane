using System.Globalization;
using Backplane.Modules.MarketCycles.Data;

namespace Backplane.Modules.MarketCycles.Features.DailyRun;

/// <summary>
/// What one economic series says about the cycle. Value is the main number, kept so it can be followed over time.
/// Change is the series' own change figure, such as its 6-month change, when it has one. Display shows both with
/// their units. Votes are the phases the reading points to, with a weight for each.
/// </summary>
internal sealed record Indicator(string Series, string Label, double Value, double? Change, string Display, string Reading, PhaseWeights Votes, DateOnly AsOf);

/// <summary>
/// The macro side of the estimate. Each series votes for one or more phases with plain rules, so a reader can
/// see why the result is what it is. The votes add up to a probability per phase.
/// </summary>
internal static class MacroRead
{
    public static IReadOnlyList<string> SeriesIds { get; } =
        ["T10Y3M", "UNRATE", "ICSA", "INDPRO", "PERMIT", "CPIAUCSL", "FEDFUNDS", "BAMLH0A0HYM2", "UMCSENT"];

    public static PhaseWeights Probabilities(IReadOnlyList<Indicator> indicators) =>
        PhaseWeights.From(p => indicators.Sum(i => i.Votes[p])).Normalized();

    /// <summary>Reads one series. Null when it doesn't go back far enough.</summary>
    public static Indicator? Read(string seriesId, DatedSeries series) => seriesId switch
    {
        "T10Y3M" => YieldCurve(series),
        "UNRATE" => Unemployment(series),
        "ICSA" => JoblessClaims(series),
        "INDPRO" => IndustrialProduction(series),
        "PERMIT" => BuildingPermits(series),
        "CPIAUCSL" => Inflation(series),
        "FEDFUNDS" => FedFunds(series),
        "BAMLH0A0HYM2" => HighYieldSpread(series),
        "UMCSENT" => ConsumerSentiment(series),
        _ => throw new ArgumentException($"There is no rule for the series '{seriesId}'.", nameof(seriesId)),
    };

    private static Indicator? YieldCurve(DatedSeries s)
    {
        if (ChangeOver(s, 6) is not { } change)
        {
            return null;
        }

        var level = s.Last.Value;
        var since = s.Last.Date.AddMonths(-24);
        var wasInverted = s.Observations.Any(o => o.Date >= since && o.Value < 0);
        var (votes, reading) = level switch
        {
            < 0 => (new PhaseWeights(Late: 1.5), "Inverted: a classic late-cycle warning"),
            _ when wasInverted && change > 0.25 => (new PhaseWeights(Early: 0.75, Recession: 1), "Steepening again after an inversion: often near the turn to recession or recovery"),
            > 1 => (new PhaseWeights(Early: 0.75, Mid: 1), "Steep and positive: expansion"),
            _ => (new PhaseWeights(Mid: 0.5, Late: 0.75), "Flat: mid to late cycle"),
        };
        return new Indicator("T10Y3M", "Yield curve (10y-3m)", level, change, $"{Signed(level, 2)}% (6m change {Signed(change, 2)})", reading, votes, s.Last.Date);
    }

    private static Indicator? Unemployment(DatedSeries s)
    {
        if (s.Count < 15)
        {
            return null;
        }

        // The Sahm rule: the 3-month average against its low of the previous 12 months.
        var averages = Enumerable.Range(0, 13).Select(back => (s.FromEnd(back) + s.FromEnd(back + 1) + s.FromEnd(back + 2)) / 3).ToList();
        var gap = averages[0] - averages.Skip(1).Min();
        var offPeak = averages.Skip(1).Max() - averages[0];
        var level = s.Last.Value;
        var (votes, reading) = gap switch
        {
            >= 0.5 => (new PhaseWeights(Recession: 2), "Sahm rule triggered: unemployment is rising fast"),
            >= 0.3 => (new PhaseWeights(Late: 1, Recession: 0.75), "Drifting up: the labor market is cooling"),
            _ when offPeak >= 0.3 => (new PhaseWeights(Early: 1.5), "Falling from a peak: recovery"),
            _ => (new PhaseWeights(Mid: 1, Late: 0.25), "Low and stable"),
        };
        return new Indicator("UNRATE", "Unemployment (Sahm gap)", level, gap, $"{Fixed(level, 1)}% (gap {Signed(gap, 2)})", reading, votes, s.Last.Date);
    }

    private static Indicator? JoblessClaims(DatedSeries s)
    {
        if (s.Count < 52)
        {
            return null;
        }

        var quarter = s.LastValues(13).Average();
        var year = s.LastValues(52).Average();
        var change = ((quarter / year) - 1) * 100;
        var (votes, reading) = change switch
        {
            > 15 => (new PhaseWeights(Recession: 1.5), "Surging"),
            > 5 => (new PhaseWeights(Late: 1, Recession: 0.5), "Trending higher"),
            < -5 when s.LastValues(26).Max() > year * 1.15 => (new PhaseWeights(Early: 1), "Falling after a spike"),
            _ => (new PhaseWeights(Mid: 1, Late: 0.25), "Steady"),
        };
        return new Indicator("ICSA", "Initial jobless claims", quarter, change, $"{Fixed(quarter / 1000, 0)}k 13wk avg ({Signed(change, 1)}% vs 52wk)", reading, votes, s.Last.Date);
    }

    private static Indicator? IndustrialProduction(DatedSeries s)
    {
        if (YearOverYear(s) is not { } growth)
        {
            return null;
        }

        var (votes, reading) = growth switch
        {
            ( < 0, < 0) => (new PhaseWeights(Recession: 1.5), "Shrinking, and getting worse"),
            ( < 0, _) => (new PhaseWeights(Early: 1.5), "Shrinking, but improving: bottoming"),
            (_, > 0) => (new PhaseWeights(Early: 0.5, Mid: 1), "Growing and accelerating"),
            _ => (new PhaseWeights(Mid: 0.25, Late: 1), "Growing but slowing"),
        };
        return new Indicator("INDPRO", "Industrial production", growth.Now, growth.Change, $"{Signed(growth.Now, 1)}% y/y (6m momentum {Signed(growth.Change, 1)})", reading, votes, s.Last.Date);
    }

    private static Indicator? BuildingPermits(DatedSeries s)
    {
        if (YearOverYear(s) is not { } growth)
        {
            return null;
        }

        var (votes, reading) = growth.Now switch
        {
            > 10 => (new PhaseWeights(Early: 1, Mid: 0.25), "Housing is turning up strongly"),
            > 0 => (new PhaseWeights(Mid: 0.75), "Housing is modestly positive"),
            > -10 => (new PhaseWeights(Late: 1), "Housing is softening"),
            _ => (new PhaseWeights(Late: 0.5, Recession: 1), "Housing is contracting sharply"),
        };
        return new Indicator("PERMIT", "Building permits", growth.Now, null, $"{Signed(growth.Now, 1)}% y/y", reading, votes, s.Last.Date);
    }

    private static Indicator? Inflation(DatedSeries s)
    {
        if (YearOverYear(s) is not { } growth)
        {
            return null;
        }

        var (votes, reading) = growth switch
        {
            ( > 3, > 0) => (new PhaseWeights(Late: 1.5), "Elevated and rising"),
            ( > 3, _) => (new PhaseWeights(Late: 0.75, Recession: 0.5), "Elevated but cooling"),
            ( < 2.5, <= 0) => (new PhaseWeights(Early: 0.75, Recession: 0.5), "Low and falling"),
            _ => (new PhaseWeights(Mid: 1), "Moderate"),
        };
        return new Indicator("CPIAUCSL", "CPI inflation", growth.Now, growth.Change, $"{Fixed(growth.Now, 1)}% y/y (6m change {Signed(growth.Change, 1)})", reading, votes, s.Last.Date);
    }

    private static Indicator? FedFunds(DatedSeries s)
    {
        if (ChangeOver(s, 12) is not { } change)
        {
            return null;
        }

        var level = s.Last.Value;
        var (votes, reading) = change switch
        {
            > 1 => (new PhaseWeights(Mid: 0.5, Late: 1), "Tightening"),
            < -1.5 => (new PhaseWeights(Early: 1, Recession: 1), "Cutting aggressively"),
            < -0.25 => (new PhaseWeights(Early: 0.25, Mid: 0.5, Late: 0.5), "Easing gradually"),
            _ => (new PhaseWeights(Mid: 0.75), "On hold"),
        };
        return new Indicator("FEDFUNDS", "Fed funds rate", level, change, $"{Fixed(level, 2)}% (12m change {Signed(change, 2)})", reading, votes, s.Last.Date);
    }

    private static Indicator? HighYieldSpread(DatedSeries s)
    {
        if (ChangeOver(s, 6) is not { } change)
        {
            return null;
        }

        var level = s.Last.Value;
        var (votes, reading) = (level, change) switch
        {
            ( > 6, _) or (_, > 1.5) => (new PhaseWeights(Recession: 1.5), "Credit stress"),
            (_, < -1) when level - change > 5 => (new PhaseWeights(Early: 1.5), "Falling fast from stressed levels: recovery"),
            (_, > 0.5) => (new PhaseWeights(Late: 1), "Widening"),
            ( < 4, _) => (new PhaseWeights(Mid: 1, Late: 0.5), "Tight: strong appetite for risk"),
            _ => (new PhaseWeights(Mid: 0.75), "Normal"),
        };
        return new Indicator("BAMLH0A0HYM2", "High-yield spread", level, change, $"{Fixed(level, 2)}% (6m change {Signed(change, 2)})", reading, votes, s.Last.Date);
    }

    private static Indicator? ConsumerSentiment(DatedSeries s)
    {
        if (ChangeOver(s, 12) is not { } change)
        {
            return null;
        }

        var level = s.Last.Value;
        var (votes, reading) = (level, change) switch
        {
            ( < 70, > 5) => (new PhaseWeights(Early: 1), "Depressed but recovering"),
            (_, < -10) => (new PhaseWeights(Late: 0.75, Recession: 0.5), "Falling sharply"),
            ( < 70, _) => (new PhaseWeights(Late: 0.5, Recession: 0.5), "Depressed"),
            _ => (new PhaseWeights(Mid: 0.75), "Healthy"),
        };
        return new Indicator("UMCSENT", "Consumer sentiment", level, change, $"{Fixed(level, 1)} (12m change {Signed(change, 1)})", reading, votes, s.Last.Date);
    }

    private static double? ChangeOver(DatedSeries s, int months) =>
        s.Count > 0 && s.AsOf(s.Last.Date.AddMonths(-months)) is { } before ? s.Last.Value - before : null;

    /// <summary>
    /// Year-over-year growth in percent, and its change over 6 months. It compares calendar months, so a month
    /// that was never published (CPI for October 2025, for example) doesn't shift the comparison.
    /// </summary>
    private static (double Now, double Change)? YearOverYear(DatedSeries s)
    {
        if (s.Count == 0)
        {
            return null;
        }

        var months = s.Observations.ToDictionary(o => MonthNumber(o.Date), o => o.Value);
        var last = MonthNumber(s.Last.Date);
        return Growth(months, last) is { } now && Growth(months, last - 6) is { } before ? (now, now - before) : null;
    }

    private static double? Growth(Dictionary<int, double> months, int month) =>
        months.TryGetValue(month, out var value) && months.TryGetValue(month - 12, out var yearAgo) ? ((value / yearAgo) - 1) * 100 : null;

    private static int MonthNumber(DateOnly date) => (date.Year * 12) + date.Month;

    private static string Fixed(double value, int decimals) => value.ToString("F" + decimals, CultureInfo.InvariantCulture);

    private static string Signed(double value, int decimals) => (value >= 0 ? "+" : "") + Fixed(value, decimals);
}
