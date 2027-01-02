using System.ComponentModel.DataAnnotations;

namespace Backplane.Modules.MarketCycles.Features.History;

public sealed record SeasonWidgetSettings
{
    /// <summary>How many days back to compare the estimate with.</summary>
    [Range(1, 3650)]
    public int CompareDays { get; init; } = 30;
}
