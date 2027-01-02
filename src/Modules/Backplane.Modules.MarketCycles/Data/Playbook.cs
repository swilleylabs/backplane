namespace Backplane.Modules.MarketCycles.Data;

internal enum PlaybookRole
{
    Neutral,
    Leads,
    Lags,
}

/// <summary>
/// Which sectors and asset classes tend to lead or lag in each phase. This is the common four-phase
/// business-cycle framework. It describes historical tendencies, not rules.
/// </summary>
internal static class Playbook
{
    public const string Benchmark = "SPY";

    public static IReadOnlyDictionary<string, string> Sectors { get; } = new Dictionary<string, string>
    {
        ["XLK"] = "Information Technology",
        ["XLC"] = "Communication Services",
        ["XLY"] = "Consumer Discretionary",
        ["XLP"] = "Consumer Staples",
        ["XLE"] = "Energy",
        ["XLF"] = "Financials",
        ["XLV"] = "Health Care",
        ["XLI"] = "Industrials",
        ["XLB"] = "Materials",
        ["XLRE"] = "Real Estate",
        ["XLU"] = "Utilities",
    };

    public static IReadOnlyDictionary<string, string> Assets { get; } = new Dictionary<string, string>
    {
        [Benchmark] = "US stocks",
        ["TLT"] = "Long Treasuries",
        ["IEF"] = "7-10y Treasuries",
        ["BIL"] = "Cash (T-bills)",
        ["DBC"] = "Commodities",
        ["GLD"] = "Gold",
        ["HYG"] = "High-yield credit",
        ["LQD"] = "Investment-grade credit",
    };

    /// <summary>Sectors whose debt and current ratios say little about their health.</summary>
    public static bool IsBalanceSheetExempt(string? sector) => sector is "XLF" or "XLRE";

    /// <summary>Maps a sector name from the index lists (GICS) or from Yahoo to its ETF.</summary>
    public static string? SectorEtf(string? sectorName) => sectorName switch
    {
        "Information Technology" or "Technology" => "XLK",
        "Communication Services" => "XLC",
        "Consumer Discretionary" or "Consumer Cyclical" => "XLY",
        "Consumer Staples" or "Consumer Defensive" => "XLP",
        "Energy" => "XLE",
        "Financials" or "Financial Services" => "XLF",
        "Health Care" or "Healthcare" => "XLV",
        "Industrials" => "XLI",
        "Materials" or "Basic Materials" => "XLB",
        "Real Estate" => "XLRE",
        "Utilities" => "XLU",
        _ => null,
    };

    public static PlaybookRole SectorRole(CyclePhase phase, string? ticker) => phase switch
    {
        CyclePhase.Early => Role(ticker, ["XLY", "XLF", "XLRE", "XLI", "XLK", "XLB"], ["XLU", "XLP", "XLV", "XLE"]),
        CyclePhase.Mid => Role(ticker, ["XLK", "XLC", "XLI"], ["XLB", "XLU"]),
        CyclePhase.Late => Role(ticker, ["XLE", "XLB", "XLP", "XLV", "XLU"], ["XLK", "XLY"]),
        CyclePhase.Recession => Role(ticker, ["XLP", "XLU", "XLV"], ["XLI", "XLK", "XLRE", "XLF", "XLY"]),
        _ => throw new ArgumentOutOfRangeException(nameof(phase), phase, null),
    };

    public static PlaybookRole AssetRole(CyclePhase phase, string? ticker) => phase switch
    {
        CyclePhase.Early => Role(ticker, ["SPY", "HYG"], ["BIL", "TLT", "GLD"]),
        CyclePhase.Mid => Role(ticker, ["SPY", "HYG"], ["BIL", "GLD"]),
        CyclePhase.Late => Role(ticker, ["DBC", "GLD", "BIL"], ["TLT", "IEF", "LQD"]),
        CyclePhase.Recession => Role(ticker, ["TLT", "IEF", "GLD", "BIL"], ["SPY", "HYG", "DBC"]),
        _ => throw new ArgumentOutOfRangeException(nameof(phase), phase, null),
    };

    private static PlaybookRole Role(string? ticker, ReadOnlySpan<string> leads, ReadOnlySpan<string> lags)
    {
        if (ticker is null)
        {
            return PlaybookRole.Neutral;
        }

        return leads.Contains(ticker) ? PlaybookRole.Leads : lags.Contains(ticker) ? PlaybookRole.Lags : PlaybookRole.Neutral;
    }
}
