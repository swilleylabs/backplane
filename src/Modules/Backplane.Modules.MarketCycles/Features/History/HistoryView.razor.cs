using Backplane.Modules.MarketCycles.Data;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;

namespace Backplane.Modules.MarketCycles.Features.History;

/// <summary>One run in full, with the trends that lead up to it.</summary>
public partial class HistoryView
{
    private const int TopPicks = 30;
    private const int MaxTableRuns = 260;
    private const int MaxChartPoints = 180;

    private HistoryRange _range = HistoryRange.Default;
    private RunHistory? _history;
    private BeforeFirstRun? _tooEarly;
    private bool _loaded;
    private bool _failed;

    // Set together with _history.
    private SeasonPosition _now = null!;
    private TrendRow _latest = null!;
    private TrendRow _first = null!;
    private TrendRow? _before;

    /// <summary>The day to show. Without it, the latest run.</summary>
    [Parameter]
    public DateOnly? On { get; set; }

    [Parameter]
    public string? RangeKey { get; set; }

    protected override async Task OnParametersSetAsync()
    {
        _range = HistoryRange.Parse(RangeKey);
        _loaded = false;
        _failed = false;
        _history = null;
        try
        {
            var result = await LoadHistory.LoadAsync(On, _range);
            _history = result switch
            {
                RunHistory history => history,
                NoRunsYet or BeforeFirstRun => null,
            };
            _tooEarly = result switch
            {
                BeforeFirstRun tooEarly => tooEarly,
                RunHistory or NoRunsYet => null,
            };
        }
        catch (Exception ex)
        {
            // The page is the boundary: the reader gets a plain message and the log gets the details.
            Logger.LogError(ex, "Loading the market cycles history failed");
            _failed = true;
            return;
        }

        _loaded = true;
        if (_history is not null)
        {
            _latest = _history.Trend[^1];
            _first = _history.Trend[0];
            _before = _history.Trend.Count > 1 ? _history.Trend[^2] : null;
            _now = SeasonPosition.Of(_latest.Blended);
        }
    }

    private IReadOnlyList<TrendPoint> Points(Func<TrendRow, PhaseWeights> estimate) =>
        [.. Sampling.Thin(_history!.Trend, MaxChartPoints).Select(t => new TrendPoint(t.RunOn, estimate(t)))]; // Only called once it has loaded.

    private static string Link(DateOnly? on, HistoryRange range) =>
        on is { } day ? $"/marketcycles?on={Format.Date(day)}&range={range.Key}" : $"/marketcycles?range={range.Key}";

    private static string PhaseName(CyclePhase phase) => phase == CyclePhase.Recession ? "recession" : $"{phase.ToString().ToLowerInvariant()}-cycle";

    private static string PointsTo(CycleIndicator indicator)
    {
        var votes = new PhaseWeights(indicator.VotesEarly, indicator.VotesMid, indicator.VotesLate, indicator.VotesRecession);
        return string.Join(", ", PhaseWeights.Phases.Where(p => votes[p] > 0).OrderByDescending(p => votes[p]).Select(p => $"{Season.Of(p).Name} {Format.Number(votes[p], 2)}"));
    }

    private static string RoleText(PlaybookRole role) => role switch
    {
        PlaybookRole.Leads => "Tends to lead",
        PlaybookRole.Lags => "Tends to lag",
        PlaybookRole.Neutral => "",
        _ => throw new ArgumentOutOfRangeException(nameof(role), role, null),
    };

    private static string PlacesText(int gained) => gained switch
    {
        > 0 => $"▲ {gained}",
        < 0 => $"▼ {-gained}",
        _ => "–",
    };
}
