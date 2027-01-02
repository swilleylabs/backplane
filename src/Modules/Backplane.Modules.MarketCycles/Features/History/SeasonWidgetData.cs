using Backplane.Abstractions;
using Backplane.Modules.MarketCycles.Data;

namespace Backplane.Modules.MarketCycles.Features.History;

public sealed record SeasonWidgetData(SeasonWidgetResult Result) : IWidgetData
{
    public bool IsEmpty => Result is NothingRecorded;
}

public union SeasonWidgetResult(SeasonReading, NothingRecorded, ModuleTurnedOff);

/// <summary>The latest run and an earlier one to compare it with. ComparedWith is null while the latest run is the only one.</summary>
public sealed record SeasonReading(DateOnly RunOn, PhaseWeights Probabilities, DateOnly PhaseSince, TrendPoint? ComparedWith);

/// <summary>The first run hasn't happened yet.</summary>
public sealed record NothingRecorded;

/// <summary>The dashboard lists the widget, but the module isn't enabled.</summary>
public sealed record ModuleTurnedOff;
