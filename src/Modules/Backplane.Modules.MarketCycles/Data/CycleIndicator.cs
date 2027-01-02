using System.ComponentModel.DataAnnotations;
using ElementSql.Attributes;
using ElementSql.Interfaces;

namespace Backplane.Modules.MarketCycles.Data;

[Table("marketcycles_indicators")]
internal sealed record CycleIndicator : EntityBase<ulong>
{
    [Key]
    public override ulong Id { get; init; }
    public ulong RunId { get; init; }
    public required string Series { get; init; }
    public required string Label { get; init; }
    public double LevelValue { get; init; }
    public double? ChangeValue { get; init; }
    public required string Display { get; init; }
    public required string Reading { get; init; }
    public double VotesEarly { get; init; }
    public double VotesMid { get; init; }
    public double VotesLate { get; init; }
    public double VotesRecession { get; init; }
    public DateOnly AsOf { get; init; }
}
