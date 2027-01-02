using System.ComponentModel.DataAnnotations;
using ElementSql.Attributes;
using ElementSql.Interfaces;

namespace Backplane.Modules.MarketCycles.Data;

[Table("marketcycles_strengths")]
internal sealed record CycleStrength : EntityBase<ulong>
{
    [Key]
    public override ulong Id { get; init; }
    public ulong RunId { get; init; }

    /// <summary>The name of the <see cref="StrengthKind"/>.</summary>
    public required string Kind { get; init; }
    public required string Ticker { get; init; }
    public required string Name { get; init; }

    /// <summary>1 for the strongest in its kind.</summary>
    public int Place { get; init; }
    public double Return1M { get; init; }
    public double Return3M { get; init; }
    public double Return6M { get; init; }
    public double Return12M { get; init; }
    public double Score { get; init; }
}

internal enum StrengthKind
{
    Sector,
    Asset,
}
