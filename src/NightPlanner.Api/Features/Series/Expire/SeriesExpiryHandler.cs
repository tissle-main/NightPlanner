using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Features.Plans;
using NightPlanner.Api.Infrastructure;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Plans;
using NightPlanner.Domain.Programs;
using NightPlanner.Domain.Series;

namespace NightPlanner.Api.Features.Series.Expire;

/// <summary>Processes the missed instances of series.</summary>
/// <param name="thisDb">Database of the application.</param>
/// <param name="thisPublished">Changes blocks that are in published plans.</param>
/// <param name="thisCalendar">Finds the current dates of nights.</param>
/// <param name="thisTimeProvider">Source of the current time.</param>
/// <param name="thisLogger">Logger to write to.</param>
internal sealed partial class SeriesExpiryHandler(
    AppDbContext thisDb,
    PublishedBlocks thisPublished,
    NightCalendar thisCalendar,
    TimeProvider thisTimeProvider,
    ILogger<SeriesExpiryHandler> thisLogger
)
{
    #region Static
    /// <summary>Logs the missed and cancelled instances of a series.</summary>
    /// <param name="logger">Logger to write to.</param>
    /// <param name="seriesId">Identifier of the series.</param>
    /// <param name="missed">Number of missed instances.</param>
    /// <param name="cancelled">Number of cancelled blocks.</param>
    /// <param name="status">New state of the series.</param>
    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Series {SeriesId}: {Missed} instances missed, {Cancelled} cancelled, status {Status}"
    )]
    private static partial void LogExpired(ILogger logger, int seriesId, int missed, int cancelled, SeriesStatus status);
    #endregion

    #region Instance
    /// <summary>Marks the missed instances under the locks and notifies the owner when the series fails.</summary>
    /// <param name="seriesId">Identifier of the series.</param>
    /// <param name="instanceIds">Identifiers of the instances.</param>
    /// <param name="firstOpenNight">First night that has not ended; the earlier ones have passed.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The missed and cancelled instances.</returns>
    private async Task<SeriesExpiry> ExpireAsync(int seriesId, int[] instanceIds, DateOnly firstOpenNight, CancellationToken cancellationToken)
    {
        CadenceSeries series = await thisDb.CadenceSeries.SingleAsync(s => s.Id == seriesId, cancellationToken);
        ScienceProgram program = await thisDb.Programs.SingleAsync(p => p.Id == series.ProgramId, cancellationToken);
        List<ObservationBlock> instances = await thisDb.ObservationBlocks.Where(o => instanceIds.Contains(o.Id)).ToListAsync(cancellationToken);
        SeriesExpiry expiry = series.Expire(instances, program, firstOpenNight);
        DateTimeOffset now = thisTimeProvider.GetUtcNow();
        int[] cancelledIds = expiry.Cancelled.Select(b => b.Id).ToArray();
        int[] goneIds = expiry.Missed.Select(b => b.Id).Concat(cancelledIds).ToArray();
        await thisPublished.RemoveAsync(goneIds, PlanVersionCause.SeriesExpiry, authorId: null, now.ToWholeMinute(), cancellationToken);
        if(expiry.HasFailed)
        {
            int missed = instances.Count(i => i.Status == ObservationBlockStatus.Missed);
            string message = FormattableString.Invariant(
                formattable: $"Series {series.Id} has failed: {missed} of {series.InstanceCount} instances missed, {cancelledIds.Length} cancelled."
            );
            thisDb.Notifications.Add(new Notification(
                recipientId: program.PrincipalInvestigatorId,
                kind: NotificationKind.SeriesFailed,
                programId: program.Id,
                seriesId: series.Id,
                message: message,
                createdAt: now
            ));
        }
        await thisDb.SaveChangesAsync(cancellationToken);
        LogExpired(thisLogger, series.Id, expiry.Missed.Count, cancelledIds.Length, series.Status);
        return expiry;
    }

    /// <summary>Returns the series with instances to process.</summary>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The series with instances to process.</returns>
    public async Task<IReadOnlyList<int>> FindDueAsync(CancellationToken cancellationToken)
    {
        if(await thisCalendar.FindFirstOpenAsync(thisTimeProvider.GetUtcNow(), cancellationToken) is not DateOnly firstOpenNight)
        {
            return [];
        }
        IQueryable<ObservationBlock> notStarted = thisDb.ObservationBlocks.Where(
            o => o.Status == ObservationBlockStatus.Pending || o.Status == ObservationBlockStatus.Scheduled
        );
        IQueryable<int> due = thisDb.CadenceSeries.Where(
            s => notStarted.Any(o => o.SeriesId == s.Id && (o.LastNight < firstOpenNight || s.Status == SeriesStatus.Failed))
        ).Select(s => s.Id);
        return await due.Order().ToListAsync(cancellationToken);
    }

    /// <summary>Processes one series and removes its missed and cancelled instances from the plans.</summary>
    /// <param name="seriesId">Identifier of the series.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Task that completes when the work is done.</returns>
    public async Task HandleAsync(int seriesId, CancellationToken cancellationToken)
    {
        if(await thisCalendar.FindFirstOpenAsync(thisTimeProvider.GetUtcNow(), cancellationToken) is not DateOnly firstOpenNight)
        {
            return;
        }
        int programId = await thisDb.CadenceSeries.Where(s => s.Id == seriesId).Select(s => s.ProgramId).SingleAsync(cancellationToken);

        //Every instance is read again under the locks, so several instances of the API can do this at the same time.
        await thisPublished.ChangeLockedAsync(
            programId: programId,
            findBlocksAsync: Task<int[]>() =>
            {
                IQueryable<int> instances = thisDb.ObservationBlocks.Where(o => o.SeriesId == seriesId).Select(o => o.Id);
                return instances.ToArrayAsync(cancellationToken);
            },
            changeAsync: ids => ExpireAsync(seriesId, ids, firstOpenNight, cancellationToken),
            cancellationToken: cancellationToken
        );
    }
    #endregion
}