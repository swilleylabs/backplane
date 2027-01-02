using System.Globalization;
using Backplane.Modules.MarketCycles.Features.DailyRun;

namespace Backplane.Modules.MarketCycles.Tests.Features.DailyRun;

public sealed class RunScheduleTests
{
    private static readonly RunSchedule _schedule = new(new TimeOnly(17, 37), TimeZoneInfo.FindSystemTimeZoneById("America/New_York"));

    [Theory]
    [InlineData("2026-11-18T17:36:00-05:00", "2026-11-17")] // A minute before Wednesday's run.
    [InlineData("2026-11-18T17:37:00-05:00", "2026-11-18")]
    [InlineData("2026-11-19T02:00:00+00:00", "2026-11-18")] // Already Thursday in UTC, still Wednesday evening in New York.
    [InlineData("2026-11-21T20:00:00-05:00", "2026-11-20")] // Saturday.
    [InlineData("2026-11-23T09:00:00-05:00", "2026-11-20")] // Monday morning.
    public void LatestDue_ReturnsTheLastWeekdayWhoseTimeHasPassed(string now, string expected)
    {
        var due = _schedule.LatestDue(DateTimeOffset.Parse(now, CultureInfo.InvariantCulture));

        Assert.Equal(DateOnly.Parse(expected, CultureInfo.InvariantCulture), due);
    }

    [Theory]
    [InlineData("2026-11-18", "2026-11-19T17:37:00-05:00")]
    [InlineData("2026-11-20", "2026-11-23T17:37:00-05:00")] // Friday to Monday.
    [InlineData("2026-03-06", "2026-03-09T17:37:00-04:00")] // The clocks go forward in between.
    public void NextAfter_ReturnsTheNextWeekdayRun(string day, string expected)
    {
        var next = _schedule.NextAfter(DateOnly.Parse(day, CultureInfo.InvariantCulture));

        Assert.Equal(DateTimeOffset.Parse(expected, CultureInfo.InvariantCulture), next);
    }
}
