using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Backplane.Modules.MarketCycles.Features.DailyRun;

/// <summary>Reads prices and company figures from Yahoo Finance's public endpoints.</summary>
internal sealed class YahooClient(HttpClient http, ILogger<YahooClient> logger)
{
    public static Uri BaseAddress { get; } = new("https://query1.finance.yahoo.com/");

    private const int MaxParallelRequests = 4;

    /// <summary>Above this share of failed tickers the result would be misleading, so the whole call fails.</summary>
    private const double MaxFailedShare = 0.1;

    private static readonly Uri _cookieAddress = new("https://fc.yahoo.com/");

    public Task<IReadOnlyDictionary<string, DatedSeries>> GetClosesAsync(IReadOnlyCollection<string> tickers, CancellationToken cancellationToken) =>
        GetEachAsync(tickers, GetClosesAsync, cancellationToken);

    public async Task<IReadOnlyDictionary<string, Fundamentals>> GetFundamentalsAsync(IReadOnlyCollection<string> tickers, CancellationToken cancellationToken)
    {
        if (tickers.Count == 0)
        {
            return new Dictionary<string, Fundamentals>();
        }

        var session = await StartSessionAsync(cancellationToken);
        return await GetEachAsync(tickers, (ticker, token) => GetFundamentalsAsync(ticker, session, token), cancellationToken);
    }

    private async Task<DatedSeries?> GetClosesAsync(string ticker, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri($"v8/finance/chart/{Uri.EscapeDataString(ticker)}?range=2y&interval=1d", UriKind.Relative));
        using var document = await GetJsonAsync(request, cancellationToken);
        return document is null ? null : ParseCloses(document.RootElement);
    }

    private async Task<Fundamentals?> GetFundamentalsAsync(string ticker, Session session, CancellationToken cancellationToken)
    {
        var path = $"v10/finance/quoteSummary/{Uri.EscapeDataString(ticker)}?modules=financialData,defaultKeyStatistics,summaryDetail,assetProfile,price&crumb={Uri.EscapeDataString(session.Crumb)}";
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(path, UriKind.Relative));
        request.Headers.Add("Cookie", session.Cookie);
        using var document = await GetJsonAsync(request, cancellationToken);
        return document is null ? null : ParseFundamentals(document.RootElement);
    }

    /// <summary>Company figures need a cookie and a matching token, which Yahoo gives to any visitor.</summary>
    private async Task<Session> StartSessionAsync(CancellationToken cancellationToken)
    {
        using var cookieResponse = await http.GetAsync(_cookieAddress, cancellationToken); // Answers 404, with the cookie.
        var cookie = cookieResponse.Headers.TryGetValues("Set-Cookie", out var cookies)
            ? string.Join("; ", cookies.Select(c => c.Split(';')[0]))
            : throw new HttpRequestException("Yahoo sent no session cookie.");

        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("v1/test/getcrumb", UriKind.Relative));
        request.Headers.Add("Cookie", cookie);
        using var response = await http.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        return new Session(cookie, await response.Content.ReadAsStringAsync(cancellationToken));
    }

    /// <summary>Null when Yahoo doesn't know the ticker.</summary>
    private async Task<JsonDocument?> GetJsonAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        using var response = await http.SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        await using var body = await response.Content.ReadAsStreamAsync(cancellationToken);
        return await JsonDocument.ParseAsync(body, cancellationToken: cancellationToken);
    }

    private async Task<IReadOnlyDictionary<string, T>> GetEachAsync<T>(IReadOnlyCollection<string> tickers, Func<string, CancellationToken, Task<T?>> get, CancellationToken cancellationToken)
        where T : class
    {
        var results = new ConcurrentDictionary<string, T>(StringComparer.Ordinal);
        var failures = new ConcurrentBag<Exception>();
        await Parallel.ForEachAsync(tickers, new ParallelOptions { MaxDegreeOfParallelism = MaxParallelRequests, CancellationToken = cancellationToken }, async (ticker, token) =>
        {
            try
            {
                if (await get(ticker, token) is { } result)
                {
                    results[ticker] = result;
                }
            }
            catch (Exception ex) when (!token.IsCancellationRequested)
            {
                // One bad ticker among hundreds shouldn't lose the day. Too many of them do, below.
                failures.Add(ex);
            }
        });

        if (failures.Count > tickers.Count * MaxFailedShare)
        {
            throw new HttpRequestException($"Yahoo failed for {failures.Count} of {tickers.Count} tickers.", failures.First());
        }

        if (!failures.IsEmpty)
        {
            logger.LogWarning(failures.First(), "Yahoo failed for {Failed} of {Total} tickers, which are left out", failures.Count, tickers.Count);
        }

        return results;
    }

    internal static DatedSeries? ParseCloses(JsonElement root)
    {
        var result = root.GetProperty("chart").GetProperty("result")[0];
        if (!result.TryGetProperty("timestamp", out var timestamps))
        {
            return null; // A known ticker without prices.
        }

        var offset = TimeSpan.FromSeconds(result.GetProperty("meta").GetProperty("gmtoffset").GetInt32());
        var closes = result.GetProperty("indicators").GetProperty("adjclose")[0].GetProperty("adjclose");
        return new DatedSeries(timestamps.EnumerateArray()
            .Zip(closes.EnumerateArray())
            .Where(day => day.Second.ValueKind == JsonValueKind.Number)
            .Select(day => new DatedValue(DateOnly.FromDateTime(DateTimeOffset.FromUnixTimeSeconds(day.First.GetInt64()).ToOffset(offset).DateTime), day.Second.GetDouble())));
    }

    internal static Fundamentals ParseFundamentals(JsonElement root)
    {
        var result = root.GetProperty("quoteSummary").GetProperty("result")[0];
        return new Fundamentals
        {
            Name = Text("price", "shortName"),
            Sector = Text("assetProfile", "sector"),
            MarketCap = Number("summaryDetail", "marketCap") ?? Number("price", "marketCap"),
            ReturnOnEquity = Number("financialData", "returnOnEquity"),
            GrossMargin = Number("financialData", "grossMargins"),
            OperatingMargin = Number("financialData", "operatingMargins"),
            ProfitMargin = Number("financialData", "profitMargins"),
            DebtToEquity = Number("financialData", "debtToEquity"),
            CurrentRatio = Number("financialData", "currentRatio"),
            FreeCashFlow = Number("financialData", "freeCashflow"),
            RevenueGrowth = Number("financialData", "revenueGrowth"),
            EarningsGrowth = Number("financialData", "earningsGrowth"),
            ForwardPe = Number("summaryDetail", "forwardPE") ?? Number("defaultKeyStatistics", "forwardPE"),
            EvToEbitda = Number("defaultKeyStatistics", "enterpriseToEbitda"),
        };

        JsonElement? Find(string module, string field) =>
            result.TryGetProperty(module, out var values) && values.ValueKind == JsonValueKind.Object && values.TryGetProperty(field, out var value) ? value : null;

        string? Text(string module, string field) => Find(module, field) is { ValueKind: JsonValueKind.String } value ? value.GetString() : null;

        // A figure is {"raw": 1.5, "fmt": "1.50"}, or {} when Yahoo has none.
        double? Number(string module, string field) =>
            Find(module, field) is { ValueKind: JsonValueKind.Object } value && value.TryGetProperty("raw", out var raw) && raw.ValueKind == JsonValueKind.Number ? raw.GetDouble() : null;
    }

    private sealed record Session(string Cookie, string Crumb);
}
