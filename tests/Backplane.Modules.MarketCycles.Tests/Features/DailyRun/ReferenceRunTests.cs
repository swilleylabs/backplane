using System.Text.Json;
using Backplane.Modules.MarketCycles.Data;
using Backplane.Modules.MarketCycles.Features.DailyRun;
using Backplane.Modules.MarketCycles.Tests.Support;

namespace Backplane.Modules.MarketCycles.Tests.Features.DailyRun;

/// <summary>The port gives the same numbers as the Python tool it replaces.</summary>
public sealed class ReferenceRunTests
{
    private const int Digits = 9;
    private static readonly ReferenceRun _reference = ReferenceRun.Instance;

    [Fact]
    public void MacroRead_MatchesTheOriginal()
    {
        var indicators = MacroRead.SeriesIds.Select(id => MacroRead.Read(id, _reference.Series[id])!).ToList();

        AssertWeights(_reference.Expected.GetProperty("macro"), MacroRead.Probabilities(indicators));
        Assert.All(indicators.Zip(_reference.Expected.GetProperty("signals").EnumerateArray()), pair =>
        {
            Assert.Equal(pair.Second.GetProperty("key").GetString(), pair.First.Series);
            Assert.Equal(pair.Second.GetProperty("value").GetString()!.Replace("chg", "change", StringComparison.Ordinal), pair.First.Display);
            Assert.Equal(pair.Second.GetProperty("asOf").GetString(), pair.First.AsOf.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
            AssertWeights(pair.Second.GetProperty("votes"), pair.First.Votes);
        });
    }

    [Fact]
    public void MarketRead_MatchesTheOriginal()
    {
        var market = MarketRead.Read(_reference.Closes);

        AssertWeights(_reference.Expected.GetProperty("market"), market.Probabilities);
        AssertStrengths(_reference.Expected.GetProperty("sectors"), market.Sectors);
        AssertStrengths(_reference.Expected.GetProperty("assets"), market.Assets);
    }

    [Fact]
    public void StockScreen_MatchesTheOriginal()
    {
        var phase = Enum.Parse<CyclePhase>(_reference.Expected.GetProperty("phase").GetString()!);
        var candidates = _reference.Universe
            .Select(m => (Member: m, Etf: Playbook.SectorEtf(m.Sector)!, Price: StockScreen.Measure(_reference.Closes[m.Ticker])!))
            .Where(s => s.Price.Drawdown <= -0.10)
            .Select(s => new Candidate(s.Member.Ticker, s.Member.Name, s.Etf, s.Price, s.Price.Return12M - StockScreen.YearReturn(_reference.Closes[s.Etf]), _reference.Fundamentals[s.Member.Ticker]))
            .ToList();

        var picks = StockScreen.Rank(candidates, phase);

        Assert.Equal(_reference.Expected.GetProperty("stats").GetProperty("beaten_down").GetInt32(), candidates.Count);
        Assert.Equal(
            _reference.Expected.GetProperty("picks").EnumerateArray().Select(p => p.GetProperty("ticker").GetString()),
            picks.Select(p => p.Candidate.Ticker));
        Assert.All(picks.Zip(_reference.Expected.GetProperty("picks").EnumerateArray()), pair =>
        {
            Assert.Equal(pair.Second.GetProperty("score").GetDouble(), pair.First.Score, Digits);
            Assert.Equal(pair.Second.GetProperty("quality").GetDouble(), pair.First.Quality, Digits);
            Assert.Equal(pair.Second.GetProperty("beaten").GetDouble(), pair.First.Beaten, Digits);
            Assert.Equal(pair.Second.GetProperty("vs_sector_12m").GetDouble(), pair.First.Candidate.VersusSector, Digits);
            Assert.Equal(pair.Second.GetProperty("drawdown").GetDouble(), pair.First.Candidate.Price.Drawdown, Digits);
            Assert.Equal(pair.Second.GetProperty("flags").GetString(), string.Join(", ", pair.First.Flags));
        });
    }

    [Theory]
    [InlineData("final")]
    [InlineData("macro")]
    [InlineData("market")]
    public void SeasonPosition_MatchesTheOriginal(string estimate)
    {
        var expected = _reference.Expected.GetProperty("positions").GetProperty(estimate);

        var position = SeasonPosition.Of(ToWeights(_reference.Expected.GetProperty(estimate)));

        Assert.Equal(expected.GetProperty("phase").GetString(), position.Phase.ToString());
        Assert.Equal(expected.GetProperty("angle").GetDouble(), position.Angle, Digits);
        Assert.Equal($"{expected.GetProperty("stage").GetString()} {expected.GetProperty("season").GetString()!.ToLowerInvariant()}", position.Label);
    }

    private static void AssertStrengths(JsonElement expected, IReadOnlyList<Strength> actual)
    {
        Assert.Equal(expected.EnumerateArray().Select(s => s.GetProperty("ticker").GetString()), actual.Select(s => s.Ticker));
        Assert.All(actual.Zip(expected.EnumerateArray()), pair =>
        {
            Assert.Equal(pair.Second.GetProperty("1m").GetDouble(), pair.First.Return1M, Digits);
            Assert.Equal(pair.Second.GetProperty("3m").GetDouble(), pair.First.Return3M, Digits);
            Assert.Equal(pair.Second.GetProperty("6m").GetDouble(), pair.First.Return6M, Digits);
            Assert.Equal(pair.Second.GetProperty("12m").GetDouble(), pair.First.Return12M, Digits);
            Assert.Equal(pair.Second.GetProperty("rs").GetDouble(), pair.First.Score, Digits);
            Assert.Equal(pair.Second.GetProperty("rs_pct").GetDouble(), pair.First.Percentile, Digits);
        });
    }

    private static PhaseWeights ToWeights(JsonElement weights) =>
        PhaseWeights.From(p => weights.TryGetProperty(p.ToString(), out var weight) ? weight.GetDouble() : 0);

    private static void AssertWeights(JsonElement expected, PhaseWeights actual)
    {
        var weights = ToWeights(expected);
        Assert.All(PhaseWeights.Phases, p => Assert.Equal(weights[p], actual[p], Digits));
    }
}
