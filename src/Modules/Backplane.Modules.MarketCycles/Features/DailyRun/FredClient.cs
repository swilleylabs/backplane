using System.Globalization;
using Microsoft.Extensions.Options;

namespace Backplane.Modules.MarketCycles.Features.DailyRun;

/// <summary>Reads economic series from the official FRED API.</summary>
internal sealed class FredClient(HttpClient http, IOptions<MarketCyclesOptions> options)
{
    public static Uri BaseAddress { get; } = new("https://api.stlouisfed.org/");

    public async Task<DatedSeries> GetSeriesAsync(string seriesId, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        // FRED takes the key only in the query string. .NET leaves query strings out of HttpClient's logs and traces (FredKeyLoggingTests, FredKeyTracingTests); don't log this.
        var path = string.Create(CultureInfo.InvariantCulture,
            $"fred/series/observations?series_id={seriesId}&observation_start={from:yyyy-MM-dd}&observation_end={to:yyyy-MM-dd}&file_type=json&api_key={Uri.EscapeDataString(options.Value.FredApiKey ?? "")}");
        using var response = await http.GetAsync(new Uri(path, UriKind.Relative), cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException($"FRED answered {(int)response.StatusCode} for the series {seriesId}. Check Modules:MarketCycles:FredApiKey if this is 400.", null, response.StatusCode);
        }

        var body = await response.Content.ReadFromJsonAsync<ObservationsResponse>(cancellationToken);
        return new DatedSeries((body?.Observations ?? [])
            .Where(o => double.TryParse(o.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out _)) // FRED writes "." for a missing value.
            .Select(o => new DatedValue(o.Date, double.Parse(o.Value, CultureInfo.InvariantCulture))));
    }

    private sealed record ObservationsResponse(IReadOnlyList<Observation> Observations);

    private sealed record Observation(DateOnly Date, string Value);
}
