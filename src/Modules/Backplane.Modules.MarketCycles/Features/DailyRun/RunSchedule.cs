namespace Backplane.Modules.MarketCycles.Features.DailyRun;

/// <summary>A run on every weekday at a fixed local time.</summary>
internal sealed class RunSchedule(TimeOnly runAt, TimeZoneInfo timeZone)
{
    /// <summary>The day of the latest run that should have happened by now. After a weekend off, that is Friday.</summary>
    public DateOnly LatestDue(DateTimeOffset now)
    {
        var local = TimeZoneInfo.ConvertTime(now, timeZone);
        var day = DateOnly.FromDateTime(local.DateTime);
        if (now < At(day))
        {
            day = day.AddDays(-1);
        }

        while (IsWeekend(day))
        {
            day = day.AddDays(-1);
        }

        return day;
    }

    /// <summary>The time of the first run after the given day.</summary>
    public DateTimeOffset NextAfter(DateOnly day)
    {
        do
        {
            day = day.AddDays(1);
        }
        while (IsWeekend(day));

        return At(day);
    }

    private DateTimeOffset At(DateOnly day)
    {
        var local = day.ToDateTime(runAt);
        if (timeZone.IsInvalidTime(local))
        {
            local = local.AddHours(1); // Skipped when the clocks go forward.
        }

        return new DateTimeOffset(local, timeZone.GetUtcOffset(local));
    }

    private static bool IsWeekend(DateOnly day) => day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
}
