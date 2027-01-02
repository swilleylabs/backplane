using Backplane.Modules.MarketCycles.Features.DailyRun;

namespace Backplane.Modules.MarketCycles.Tests.Support;

/// <summary>Serves the reference inputs. Tests turn parts of it off to see how a run copes.</summary>
internal sealed class FakeMarketData : IMarketData
{
    private readonly ReferenceRun _reference = ReferenceRun.Instance;

    public HashSet<string> FailingSeries { get; } = [];

    public bool IndexListFails { get; set; }

    public int IndexListCalls { get; private set; }

    public Task<DatedSeries> GetSeriesAsync(string seriesId, DateOnly from, DateOnly to, CancellationToken cancellationToken) =>
        FailingSeries.Contains(seriesId) ? throw new HttpRequestException("FRED is down") : Task.FromResult(_reference.Series[seriesId]);

    public Task<IReadOnlyDictionary<string, DatedSeries>> GetClosesAsync(IReadOnlyCollection<string> tickers, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyDictionary<string, DatedSeries>>(Pick(_reference.Closes, tickers));

    public Task<IReadOnlyDictionary<string, Fundamentals>> GetFundamentalsAsync(IReadOnlyCollection<string> tickers, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyDictionary<string, Fundamentals>>(Pick(_reference.Fundamentals, tickers));

    public Task<IReadOnlyList<IndexMember>> GetIndexMembersAsync(string index, CancellationToken cancellationToken)
    {
        IndexListCalls++;
        return IndexListFails ? throw new HttpRequestException("Wikipedia is down") : Task.FromResult(_reference.Universe);
    }

    private static Dictionary<string, T> Pick<T>(IReadOnlyDictionary<string, T> all, IReadOnlyCollection<string> tickers) =>
        tickers.Where(all.ContainsKey).ToDictionary(t => t, t => all[t]);
}
