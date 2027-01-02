namespace Backplane.Modules.MarketCycles.Features.History;

/// <summary>How far back the trends go. Key is its value in the page's address.</summary>
internal sealed record HistoryRange(string Key, string Label, int? Days)
{
    public static IReadOnlyList<HistoryRange> All { get; } =
    [
        new("30d", "30 days", 30),
        new("90d", "90 days", 90),
        new("1y", "1 year", 365),
        new("all", "All", null),
    ];

    public static HistoryRange Default => All[1];

    /// <summary>The range with a key from the address, or the default when there is no such range.</summary>
    public static HistoryRange Parse(string? key) => All.FirstOrDefault(r => r.Key == key) ?? Default;

    public DateOnly From(DateOnly to) => Days is { } days ? to.AddDays(-days) : DateOnly.MinValue;
}
