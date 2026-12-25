using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using NightPlanner.Api.Features.Plans;
using NightPlanner.Api.Features.Plans.Replan;
using NightPlanner.Api.Jobs;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Nights;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Plans;
using NightPlanner.Domain.Weather;
using NightPlanner.Planning.Rules;

namespace NightPlanner.Api.Features.WeatherUpdates.Process;

internal sealed partial class WeatherUpdateHandler(
    AppDbContext thisDb,
    PlanOpener thisOpener,
    PlanReplanner thisReplanner,
    TimeProvider thisTimeProvider,
    ILogger<WeatherUpdateHandler> thisLogger
) : IJobHandler
{
    #region Static
    private static readonly ReplanTrigger Trigger = new(RuleCodes.Weather, ReturnReason.Weather, PlanVersionCause.Weather, AuthorId: null);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Weather update {UpdateId} changed plan {PlanId}: {Removed} removed, {Added} added, {Unchanged} unchanged"
    )]
    private static partial void LogReplanned(ILogger logger, Guid updateId, Guid planId, int removed, int added, int unchanged);
    #endregion

    #region Instance
    private async Task StoreForecastAsync(int siteId, IReadOnlyList<WeatherForecastHour> forecast, CancellationToken cancellationToken)
    {
        DateTimeOffset[] starts = forecast.Select(h => h.Start).ToArray();
        IQueryable<WeatherForecastHour> known = thisDb.WeatherForecastHours.Where(h => h.SiteId == siteId && starts.Contains(h.Start));
        Dictionary<DateTimeOffset, WeatherForecastHour> stored = await known.ToDictionaryAsync(h => h.Start, cancellationToken);
        foreach(WeatherForecastHour hour in forecast)
        {
            if(stored.TryGetValue(hour.Start, out WeatherForecastHour? previous))
            {
                previous.Replace(hour);
            }
            else
            {
                thisDb.WeatherForecastHours.Add(hour);
            }
        }
        await thisDb.SaveChangesAsync(cancellationToken);
    }
    private async Task<IReadOnlyList<OpenedPlan>> OpenPlansAsync(
        int siteId,
        IReadOnlyList<WeatherForecastHour> forecast,
        CancellationToken cancellationToken
    )
    {
        DateTimeOffset now = thisTimeProvider.GetUtcNow();
        DateTimeOffset from = forecast.Min(h => h.Start);
        DateTimeOffset to = forecast.Max(h => h.End);
        IQueryable<Night> between = thisDb.Nights.AsNoTracking().Where(n => n.SiteId == siteId && n.End > now && n.Start < to && n.End > from);
        List<Night> nights = await between.ToListAsync(cancellationToken);

        //Also the nights without a published plan: one may be being published right now by the previous forecast.
        int[] affected = nights.Where(n => forecast.Any(h => h.Interval.Overlaps(n.Interval))).Select(n => n.Id).ToArray();
        IReadOnlyList<OpenedPlan> plans = await thisOpener.OpenForReplanningAsync(affected, cancellationToken);
        return plans.OrderBy(p => p.Night.Start).ToList();
    }
    #endregion

    #region IJobHandler
    public async Task HandleAsync(BackgroundJob job, CancellationToken cancellationToken)
    {
        WeatherUpdatePayload payload = job.ReadPayload();
        IReadOnlyList<WeatherForecastHour> forecast = payload.ToForecast();

        //The forecast, the plans and the completed job are committed together. After a crash none of them is, so the update can be repeated.
        await using IDbContextTransaction transaction = await thisDb.Database.BeginTransactionAsync(cancellationToken);
        await StoreForecastAsync(payload.SiteId, forecast, cancellationToken);
        IReadOnlyList<OpenedPlan> plans = await OpenPlansAsync(payload.SiteId, forecast, cancellationToken);
        IReadOnlyList<ReplannedNight> replanned = await thisReplanner.ReplanAsync(plans, Trigger, cancellationToken);
        WeatherUpdateResult result = new(replanned.Select(r => r.ToResponse()).ToList());
        job.Complete(JsonSerializer.Serialize(result, JsonSerializerOptions.Web), thisTimeProvider.GetUtcNow());
        await thisDb.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        foreach(ReplannedNight night in replanned)
        {
            LogReplanned(
                logger: thisLogger,
                updateId: job.Id,
                planId: night.Opened.Plan.Id,
                removed: night.Removal.Removed.Count,
                added: night.Refill.Added.Count,
                unchanged: night.Unchanged
            );
        }
    }
    #endregion
}