using System.Text.Json;
using Backplane.Modules.MarketCycles.Features.DailyRun;

namespace Backplane.Modules.MarketCycles.Tests.Support;

/// <summary>
/// Synthetic inputs, and what the original Python tool (rswilley/market-cycles at 701d951) computed from them.
/// The names and figures are made up.
/// </summary>
internal sealed class ReferenceRun
{
    private ReferenceRun(JsonElement root)
    {
        Expected = root.GetProperty("expected");
        Series = root.GetProperty("series").EnumerateObject().ToDictionary(
            s => s.Name,
            s => ToSeries(s.Value.GetProperty("dates"), s.Value.GetProperty("values")));
        Closes = root.GetProperty("prices").EnumerateObject().ToDictionary(p => p.Name, p => ToSeries(root.GetProperty("priceDates"), p.Value));
        Universe = [.. root.GetProperty("universe").EnumerateArray().Select(m =>
            new IndexMember(m.GetProperty("ticker").GetString()!, m.GetProperty("name").GetString(), m.GetProperty("sector").GetString()))];
        Fundamentals = root.GetProperty("fundamentals").EnumerateObject().ToDictionary(f => f.Name, f => ToFundamentals(f.Value));
    }

    public static ReferenceRun Instance { get; } = Load();

    public static DateOnly Date { get; } = new(2026, 11, 20);

    public JsonElement Expected { get; }

    public IReadOnlyDictionary<string, DatedSeries> Series { get; }

    public IReadOnlyDictionary<string, DatedSeries> Closes { get; }

    public IReadOnlyList<IndexMember> Universe { get; }

    public IReadOnlyDictionary<string, Fundamentals> Fundamentals { get; }

    private static ReferenceRun Load()
    {
        using var stream = typeof(ReferenceRun).Assembly.GetManifestResourceStream("Backplane.Modules.MarketCycles.Tests.Reference.reference.json")!;
        using var document = JsonDocument.Parse(stream);
        return new ReferenceRun(document.RootElement.Clone());
    }

    private static DatedSeries ToSeries(JsonElement dates, JsonElement values) =>
        new(dates.EnumerateArray().Zip(values.EnumerateArray(), (d, v) => new DatedValue(DateOnly.Parse(d.GetString()!, System.Globalization.CultureInfo.InvariantCulture), v.GetDouble())));

    private static Fundamentals ToFundamentals(JsonElement f)
    {
        double? Get(string name) => f.GetProperty(name) is { ValueKind: JsonValueKind.Number } value ? value.GetDouble() : null;
        return new Fundamentals
        {
            MarketCap = Get("marketCap"),
            ReturnOnEquity = Get("returnOnEquity"),
            GrossMargin = Get("grossMargins"),
            OperatingMargin = Get("operatingMargins"),
            ProfitMargin = Get("profitMargins"),
            DebtToEquity = Get("debtToEquity"),
            CurrentRatio = Get("currentRatio"),
            FreeCashFlow = Get("freeCashflow"),
            RevenueGrowth = Get("revenueGrowth"),
            EarningsGrowth = Get("earningsGrowth"),
            ForwardPe = Get("forwardPE"),
            EvToEbitda = Get("enterpriseToEbitda"),
        };
    }
}
