using Backplane.Modules.MarketCycles.Features.DailyRun;

namespace Backplane.Modules.MarketCycles.Tests.Features.DailyRun;

public sealed class MacroReadTests
{
    [Theory]
    [InlineData(3.0, 3.2, "Inverted: a classic late-cycle warning", -0.4)]
    [InlineData(-0.5, 0.3, "Steepening again after an inversion: often near the turn to recession or recovery", 0.6)]
    [InlineData(1.4, 1.5, "Steep and positive: expansion", 1.6)]
    [InlineData(0.5, 0.4, "Flat: mid to late cycle", 0.5)]
    public void Read_YieldCurve_DescribesItsLevelAndHistory(double yearAgo, double halfYearAgo, string reading, double now)
    {
        var series = Monthly(24, back => back switch
        {
            0 => now,
            <= 6 => halfYearAgo,
            _ => yearAgo,
        });

        Assert.Equal(reading, MacroRead.Read("T10Y3M", series)!.Reading);
    }

    [Theory]
    [InlineData(4.0, 4.9, "Sahm rule triggered: unemployment is rising fast")]
    [InlineData(4.0, 4.4, "Drifting up: the labor market is cooling")]
    [InlineData(5.0, 4.5, "Falling from a peak: recovery")]
    [InlineData(4.0, 4.0, "Low and stable")]
    public void Read_Unemployment_ComparesTheLast3MonthsWithTheYearBefore(double before, double lastThreeMonths, string reading)
    {
        var series = Monthly(18, back => back < 3 ? lastThreeMonths : before);

        Assert.Equal(reading, MacroRead.Read("UNRATE", series)!.Reading);
    }

    [Fact]
    public void Read_WhenAMonthWasNeverPublished_StillComparesWithTheSameMonthAYearEarlier()
    {
        var complete = Monthly(30, back => 300 * Math.Pow(1.002, -back));
        var withGap = new DatedSeries(complete.Observations.Where((_, i) => i != complete.Count - 9));

        Assert.Equal(MacroRead.Read("CPIAUCSL", complete)!.Value, MacroRead.Read("CPIAUCSL", withGap)!.Value, 9);
        Assert.Equal(MacroRead.Read("CPIAUCSL", complete)!.Change!.Value, MacroRead.Read("CPIAUCSL", withGap)!.Change!.Value, 9);
    }

    [Theory]
    [MemberData(nameof(SeriesIds))]
    public void Read_WithoutEnoughHistory_ReturnsNull(string seriesId)
    {
        Assert.Null(MacroRead.Read(seriesId, Monthly(2, _ => 1)));
        Assert.Null(MacroRead.Read(seriesId, new DatedSeries([])));
    }

    public static TheoryData<string> SeriesIds() => [.. MacroRead.SeriesIds];

    private static DatedSeries Monthly(int months, Func<int, double> valueMonthsBack) =>
        new(Enumerable.Range(0, months).Select(back => new DatedValue(new DateOnly(2026, 10, 1).AddMonths(-back), valueMonthsBack(back))));
}
