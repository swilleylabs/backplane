namespace Backplane.Modules.MarketCycles.Features.DailyRun;

/// <summary>The outside sources a run reads. Every call throws when the source fails.</summary>
internal interface IMarketData
{
    Task<DatedSeries> GetSeriesAsync(string seriesId, DateOnly from, DateOnly to, CancellationToken cancellationToken);

    /// <summary>Two years of daily closes, adjusted for splits and dividends. Tickers the source doesn't know are left out.</summary>
    Task<IReadOnlyDictionary<string, DatedSeries>> GetClosesAsync(IReadOnlyCollection<string> tickers, CancellationToken cancellationToken);

    /// <summary>Company figures. Tickers the source doesn't know are left out.</summary>
    Task<IReadOnlyDictionary<string, Fundamentals>> GetFundamentalsAsync(IReadOnlyCollection<string> tickers, CancellationToken cancellationToken);

    Task<IReadOnlyList<IndexMember>> GetIndexMembersAsync(string index, CancellationToken cancellationToken);
}
