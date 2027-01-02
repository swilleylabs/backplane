using System.Globalization;
using Backplane.Modules.MarketCycles.Data;

namespace Backplane.Modules.MarketCycles.Features.History;

/// <summary>Turns numbers into text, the same way whatever the server's culture is.</summary>
internal static class Format
{
    private const string Missing = "–";

    public static string Date(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static string Percent(double? value, int decimals = 0) =>
        value is { } v ? (v * 100).ToString("F" + decimals, CultureInfo.InvariantCulture) + "%" : Missing;

    public static string SignedPercent(double value) => Signed(value * 100, 1) + "%";

    /// <summary>A change between two shares, in percentage points.</summary>
    public static string Points(double change) => Math.Round(change * 100) is var points && points == 0 ? "0" : Signed(points, 0);

    /// <summary>A change in an indicator, with decimals only where they matter.</summary>
    public static string Change(double change) => Math.Abs(change) >= 1000
        ? (change > 0 ? "+" : "") + change.ToString("N0", CultureInfo.InvariantCulture)
        : Signed(change, 2);

    public static string Number(double? value, int decimals) => value?.ToString("F" + decimals, CultureInfo.InvariantCulture) ?? Missing;

    public static string MarketCap(decimal? value) => value switch
    {
        null => Missing,
        >= 1_000_000_000_000 => "$" + (value.Value / 1_000_000_000_000).ToString("F2", CultureInfo.InvariantCulture) + "T",
        _ => "$" + (value.Value / 1_000_000_000).ToString("F1", CultureInfo.InvariantCulture) + "B",
    };

    /// <summary>A coordinate in an SVG.</summary>
    public static string Svg(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    public static string Color(CyclePhase phase) => $"var(--color-chart-{(int)phase + 1})";

    private static string Signed(double value, int decimals) => (value > 0 ? "+" : "") + value.ToString("F" + decimals, CultureInfo.InvariantCulture);
}
