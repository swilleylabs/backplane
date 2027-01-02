using Backplane.Abstractions;
using ElementSql;
using ElementSql.Interfaces;
using Microsoft.Extensions.Options;

namespace Backplane.Modules.MarketCycles.Features.History;

internal sealed class SeasonWidgetLoader(IOptions<MarketCyclesOptions> options, IStorageManager? storage) : IWidgetLoader<SeasonWidgetSettings, SeasonWidgetData>
{
    public async Task<SeasonWidgetData> LoadAsync(SeasonWidgetSettings settings, CancellationToken cancellationToken)
    {
        if (!options.Value.Enabled || storage is null)
        {
            return new SeasonWidgetData(new ModuleTurnedOff());
        }

        // ElementSql's methods take no cancellation token, so there is nothing to pass it to.
        using var session = await storage.StartSessionAsync(MarketCyclesModule.ModuleId);
        if (await session.QuerySingleOrDefaultAsync(new RunAtQuery(DateOnly.MaxValue)) is not { } run)
        {
            return new SeasonWidgetData(new NothingRecorded());
        }

        var since = await session.QuerySingleAsync(new PhaseSinceQuery(run));

        // Newest first, so the last row is the oldest run in the period. That is the best there is while the history is short.
        var trend = (await session.QueryAsync(new TrendQuery(run.RunOn.AddDays(-settings.CompareDays), run.RunOn))).ToList();
        var earlier = trend.Count > 1 ? new TrendPoint(trend[^1].RunOn, trend[^1].Blended) : null;
        return new SeasonWidgetData(new SeasonReading(run.RunOn, trend[0].Blended, since.Since, earlier));
    }
}
