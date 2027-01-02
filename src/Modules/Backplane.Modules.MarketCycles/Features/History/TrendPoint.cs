using Backplane.Modules.MarketCycles.Data;

namespace Backplane.Modules.MarketCycles.Features.History;

/// <summary>The probabilities of one day, for a chart.</summary>
public sealed record TrendPoint(DateOnly Date, PhaseWeights Probabilities);
