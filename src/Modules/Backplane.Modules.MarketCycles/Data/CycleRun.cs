using System.ComponentModel.DataAnnotations;
using ElementSql.Attributes;
using ElementSql.Interfaces;

namespace Backplane.Modules.MarketCycles.Data;

/// <summary>One day's reading of the cycle. There is at most one per day: running a day again replaces it.</summary>
[Table("marketcycles_runs")]
internal sealed record CycleRun : EntityBase<ulong>
{
    [Key]
    public override ulong Id { get; init; }
    public DateOnly RunOn { get; init; }
    public DateTime CompletedAtUtc { get; init; }

    /// <summary>The name of the <see cref="CyclePhase"/>. Dapper would write the enum as a number.</summary>
    public required string Phase { get; init; }
    public double MacroWeight { get; init; }
    public double BlendedEarly { get; init; }
    public double BlendedMid { get; init; }
    public double BlendedLate { get; init; }
    public double BlendedRecession { get; init; }
    public double MacroEarly { get; init; }
    public double MacroMid { get; init; }
    public double MacroLate { get; init; }
    public double MacroRecession { get; init; }
    public double MarketEarly { get; init; }
    public double MarketMid { get; init; }
    public double MarketLate { get; init; }
    public double MarketRecession { get; init; }

    /// <summary>The name of the <see cref="Data.ScreenStatus"/>.</summary>
    public required string ScreenStatus { get; init; }
    public double MinDrawdown { get; init; }
    public int UniverseCount { get; init; }
    public int PricedCount { get; init; }
    public int BeatenDownCount { get; init; }
    public int QualityCount { get; init; }
}

internal enum ScreenStatus
{
    /// <summary>The stock screen is turned off.</summary>
    Off,
    Completed,

    /// <summary>Stock data couldn't be loaded. The cycle reading was still saved.</summary>
    Failed,
}
