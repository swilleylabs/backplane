namespace Backplane.Modules.MarketCycles.Features.DailyRun;

/// <summary>FRED for economic data, Yahoo Finance for prices and company figures, Wikipedia for index members.</summary>
internal sealed class LiveMarketData(FredClient fred, YahooClient yahoo, IndexMembersClient indexes) : IMarketData
{
    public Task<DatedSeries> GetSeriesAsync(string seriesId, DateOnly from, DateOnly to, CancellationToken cancellationToken) =>
        fred.GetSeriesAsync(seriesId, from, to, cancellationToken);

    public Task<IReadOnlyDictionary<string, DatedSeries>> GetClosesAsync(IReadOnlyCollection<string> tickers, CancellationToken cancellationToken) =>
        yahoo.GetClosesAsync(tickers, cancellationToken);

    public Task<IReadOnlyDictionary<string, Fundamentals>> GetFundamentalsAsync(IReadOnlyCollection<string> tickers, CancellationToken cancellationToken) =>
        yahoo.GetFundamentalsAsync(tickers, cancellationToken);

    public Task<IReadOnlyList<IndexMember>> GetIndexMembersAsync(string index, CancellationToken cancellationToken) =>
        indexes.GetMembersAsync(index, cancellationToken);
}
