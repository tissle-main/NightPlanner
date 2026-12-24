using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using NightPlanner.Api.Features.Plans;
using NightPlanner.Api.Infrastructure;
using NightPlanner.Api.Jobs;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Nights;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Plans;
using NightPlanner.Domain.Programs;
using NightPlanner.Domain.Weather;
using NightPlanner.Planning;
using NightPlanner.Planning.Replanning;
using NightPlanner.Planning.Rules;
using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Api.Features.WeatherUpdates.Process;

internal sealed partial class WeatherUpdateHandler(
    AppDbContext thisDb,
    PlanOpener thisOpener,
    PlanningSnapshotLoader thisLoader,
    TimeProvider thisTimeProvider,
    ILogger<WeatherUpdateHandler> thisLogger
) : IJobHandler
{
    #region Static
    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Weather update {UpdateId} changed plan {PlanId}: {Removed} removed, {Added} added, {Unchanged} unchanged"
    )]
    private static partial void LogReplanned(ILogger logger, Guid updateId, Guid planId, int removed, int added, int unchanged);

    private static void Remove(NightRemoval removal, OpenedPlan opened)
    {
        foreach(RemovedAssignment removed in removal.Removed)
        {
            ObservationBlock block = opened.Blocks[removed.Assignment.BlockId];
            block.ReturnToPending(opened.ProgramOf(block), ReturnReason.Weather);
            opened.Plan.Unassign(block.Id);
        }
    }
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
    private async Task<NightRemoval> RemoveAsync(OpenedPlan opened, DateTimeOffset now, CancellationToken cancellationToken)
    {
        PlanningSnapshot snapshot = await thisLoader.LoadBlocksAsync(
            site: opened.Site,
            night: opened.Night,
            blockIds: opened.Blocks.Keys.ToArray(),
            now: now,
            cancellationToken: cancellationToken
        );
        NightRemoval removal = NightReplanner.RemoveViolating(
            night: new PublishedNight(snapshot, opened.Plan.ToChecked()),
            rule: RuleCodes.Weather,
            cancellationToken: cancellationToken
        );
        Remove(removal, opened);
        await thisDb.SaveChangesAsync(cancellationToken);
        return removal;
    }
    private async Task AddAsync(NightRefill refill, OpenedPlan opened, CancellationToken cancellationToken)
    {
        int[] ids = refill.Added.Select(a => a.BlockId).ToArray();
        IQueryable<ObservationBlock> added = thisDb.ObservationBlocks.Where(o => ids.Contains(o.Id));
        Dictionary<int, ObservationBlock> blocks = await added.ToDictionaryAsync(o => o.Id, cancellationToken);
        int[] programIds = blocks.Values.Select(b => b.ProgramId).OfType<int>().Distinct().ToArray();
        IQueryable<ScienceProgram> owners = thisDb.Programs.Where(p => programIds.Contains(p.Id));
        Dictionary<int, ScienceProgram> programs = await owners.ToDictionaryAsync(p => p.Id, cancellationToken);
        foreach(DraftAssignment assignment in refill.Added)
        {
            ObservationBlock block = blocks[assignment.BlockId];
            block.Schedule(block.ProgramId is int programId ? programs[programId] : null);
            opened.Plan.Assign(block.Id, assignment.TelescopeId, assignment.InstrumentId, assignment.Start, assignment.End);
        }
        await thisDb.SaveChangesAsync(cancellationToken);
        await thisDb.RemoveUnscheduledAsync(opened.Plan.Id, ids, cancellationToken);
    }
    private async Task<NightRefill> FillAsync(
        OpenedPlan opened,
        IReadOnlyCollection<int> removedIds,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        IReadOnlyList<DraftAssignment> kept = opened.Plan.ToChecked();
        PlanningSnapshot snapshot = await thisLoader.LoadReplanningAsync(
            site: opened.Site,
            night: opened.Night,
            plannedIds: kept.Select(a => a.BlockId).ToArray(),
            removedIds: removedIds,
            now: now,
            cancellationToken: cancellationToken
        );
        NightRefill refill = NightReplanner.Fill(new PublishedNight(snapshot, kept), cancellationToken);
        await AddAsync(refill, opened, cancellationToken);
        return refill;
    }
    private async Task<List<ReplannedNight>> ReplanAsync(IReadOnlyList<OpenedPlan> plans, CancellationToken cancellationToken)
    {
        //Read after the locks: the wait can be long enough for another block to start.
        DateTimeOffset now = thisTimeProvider.GetUtcNow();

        //All nights are cleared before the first one is filled, so that a block removed from a later night can take an earlier one.
        List<IReadOnlyList<PlanVersionAssignment>> previous = plans.Select(p => p.Plan.CopyAssignments()).ToList();
        List<NightRemoval> removals = [];
        foreach(OpenedPlan opened in plans)
        {
            removals.Add(await RemoveAsync(opened, now, cancellationToken));
        }
        int[] removedIds = removals.SelectMany(r => r.Removed).Select(r => r.Assignment.BlockId).ToArray();
        List<ReplannedNight> replanned = [];
        foreach((OpenedPlan opened, NightRemoval removal, IReadOnlyList<PlanVersionAssignment> before) in plans.Zip(removals, previous))
        {
            int unchanged = opened.Plan.Assignments.Count;
            NightRefill refill = await FillAsync(opened, removedIds, now, cancellationToken);
            if(opened.Plan.RecordChange(before, PlanVersionCause.Weather, authorId: null, now.ToWholeMinute()) is PlanVersion version)
            {
                thisDb.PlanVersions.Add(version);
            }
            replanned.Add(new ReplannedNight(opened, removal, refill, unchanged));
        }
        return replanned;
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
        List<ReplannedNight> replanned = await ReplanAsync(plans, cancellationToken);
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