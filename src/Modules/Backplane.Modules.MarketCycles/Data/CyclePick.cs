using System.ComponentModel.DataAnnotations;
using ElementSql.Attributes;
using ElementSql.Interfaces;

namespace Backplane.Modules.MarketCycles.Data;

/// <summary>A stock that passed the screen. Every one is stored, not only the ones a page shows.</summary>
[Table("marketcycles_picks")]
internal sealed record CyclePick : EntityBase<ulong>
{
    [Key]
    public override ulong Id { get; init; }
    public ulong RunId { get; init; }

    /// <summary>1 for the best score.</summary>
    public int Place { get; init; }
    public required string Ticker { get; init; }
    public required string Name { get; init; }
    public string? SectorTicker { get; init; }
    public double Score { get; init; }
    public double Quality { get; init; }
    public double Beaten { get; init; }
    public double PhaseFit { get; init; }
    public decimal Price { get; init; }
    public double Drawdown { get; init; }
    public double VersusSector { get; init; }
    public double? ReturnOnEquity { get; init; }
    public double? OperatingMargin { get; init; }
    public double? FreeCashFlowYield { get; init; }
    public double? DebtToEquity { get; init; }
    public double? ForwardPe { get; init; }
    public decimal? MarketCap { get; init; }
    public required string Flags { get; init; }
}
