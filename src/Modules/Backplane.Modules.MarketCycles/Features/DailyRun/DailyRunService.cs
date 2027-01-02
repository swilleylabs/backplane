using Backplane.Modules.MarketCycles.Data;
using ElementSql;
using ElementSql.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Backplane.Modules.MarketCycles.Features.DailyRun;

/// <summary>
/// Records a run every weekday. It looks at which day is due rather than at the clock alone, so a run missed
/// while the host was down is caught up at the next start, and a restart doesn't repeat a finished day.
/// </summary>
internal sealed class DailyRunService(IServiceScopeFactory scopes, IStorageManager storage, IOptions<MarketCyclesOptions> options, TimeProvider time, ILogger<DailyRunService> logger) : BackgroundService
{
    public const int MaxAttempts = 4;
    public static readonly TimeSpan RetryDelay = TimeSpan.FromMinutes(30);

    private readonly RunSchedule _schedule = new(options.Value.RunAt, TimeZoneInfo.FindSystemTimeZoneById(options.Value.TimeZone));

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var (day, attempts) = (DateOnly.MinValue, 0);
        while (!stoppingToken.IsCancellationRequested)
        {
            var due = _schedule.LatestDue(time.GetUtcNow());
            (day, attempts) = due == day ? (day, attempts + 1) : (due, 1);

            var done = await TryRecordAsync(due, stoppingToken);
            if (!done && attempts == MaxAttempts)
            {
                logger.LogError("Gave up on the run for {RunOn} after {Attempts} attempts", due, attempts);
            }

            var next = _schedule.NextAfter(due) - time.GetUtcNow();
            var wait = done || attempts >= MaxAttempts || next < RetryDelay ? next : RetryDelay;
            if (wait > TimeSpan.Zero)
            {
                await Task.Delay(wait, time, stoppingToken);
            }
        }
    }

    /// <summary>False when the day should be tried again.</summary>
    private async Task<bool> TryRecordAsync(DateOnly due, CancellationToken stoppingToken)
    {
        try
        {
            if (await IsCompleteAsync(due))
            {
                return true;
            }

            await using var scope = scopes.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<RecordDailyRun>().RunAsync(due, stoppingToken) switch
            {
                Recorded recorded => LogRecorded(due, recorded),
                RecordedWithoutScreen => false, // RecordDailyRun logged why.
                NotEnoughData missing => LogNotEnoughData(due, missing),
            };
        }
        catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
        {
            // The boundary of the background loop: a failed day must not end the schedule.
            logger.LogWarning(ex, "The run for {RunOn} failed", due);
            return false;
        }
    }

    private async Task<bool> IsCompleteAsync(DateOnly runOn)
    {
        using var session = await storage.StartSessionAsync(MarketCyclesModule.ModuleId);
        var status = await session.QuerySingleOrDefaultAsync(new RunStatusQuery(runOn));
        return status is not null && status.ScreenStatus != nameof(ScreenStatus.Failed);
    }

    private bool LogRecorded(DateOnly due, Recorded recorded)
    {
        logger.LogInformation("Recorded the run for {RunOn}: {Phase}, {Picks} stocks", due, recorded.Phase, recorded.Picks);
        return true;
    }

    private bool LogNotEnoughData(DateOnly due, NotEnoughData missing)
    {
        logger.LogWarning("The run for {RunOn} had too little data: {Reason}", due, missing.Reason);
        return false;
    }
}
