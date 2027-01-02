using Backplane.Abstractions;
using Backplane.Modules.MarketCycles.Data;

namespace Backplane.Modules.MarketCycles.Features.History;

/// <summary>The latest run and an earlier one to compare it with. Empty before the first run.</summary>
public sealed record SeasonWidgetData(SeasonReading? Latest) : IWidgetData
{
    public bool IsEmpty => Latest is null;
}

/// <summary>ComparedWith is null while the latest run is the only one.</summary>
public sealed record SeasonReading(DateOnly RunOn, PhaseWeights Probabilities, DateOnly PhaseSince, TrendPoint? ComparedWith);
