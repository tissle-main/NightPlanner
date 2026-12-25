using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using NightPlanner.Api.Infrastructure;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Series;
using NightPlanner.Domain.Sites;

namespace NightPlanner.Api.Features.Series.Submit;

internal sealed partial class SubmitSeriesHandler(
    AppDbContext thisDb,
    NightCalendar thisCalendar,
    TimeProvider thisTimeProvider,
    ILogger<SubmitSeriesHandler> thisLogger
)
{
    #region Static
    [LoggerMessage(Level = LogLevel.Information, Message = "Submitted series {SeriesId} of {Instances} instances to program {ProgramId}")]
    private static partial void LogSubmitted(ILogger logger, int seriesId, int instances, int programId);
    #endregion

    #region Instance
    public async Task<SeriesResponse> HandleAsync(int programId, SubmitSeriesRequest request, string userId, CancellationToken cancellationToken)
    {
        DateTimeOffset now = thisTimeProvider.GetUtcNow();
        CadenceSeries series = new(
            programId: programId,
            instanceCount: request.Instances!.Value,
            periodNights: request.PeriodNights!.Value,
            toleranceNights: request.ToleranceNights!.Value,
            anchorNight: request.AnchorNight!.Value
        );
        if(await thisCalendar.FindNextAsync(now, cancellationToken) is DateOnly nextNight)
        {
            series.RequireNotBefore(nextNight);
        }
        SeriesTemplate template = new(
            TargetId: request.TargetId!.Value,
            DurationMinutes: request.DurationMinutes!.Value,
            RequiredCapabilities: request.RequiredCapabilities!,
            MaxCloudCover: request.MaxCloudCover!.Value,
            MaxSeeing: request.MaxSeeing!.Value,
            MaxMoonIllumination: request.MaxMoonIllumination,
            MinMoonDistanceDeg: request.MinMoonDistanceDeg
        );
        List<Instrument> instruments = await thisDb.Instruments.AsNoTracking().ToListAsync(cancellationToken);

        //The instances need the identifier of the series, so it is saved first. An invalid template rolls it back.
        await using IDbContextTransaction transaction = await thisDb.Database.BeginTransactionAsync(cancellationToken);
        thisDb.CadenceSeries.Add(series);
        await thisDb.SaveChangesAsync(cancellationToken);
        IReadOnlyList<ObservationBlock> instances = series.CreateInstances(template, now.ToWholeMinute());
        instances[0].RequireCoveredBy(instruments);
        thisDb.ObservationBlocks.AddRange(instances);
        await thisDb.SaveChangesAsync(cancellationToken);
        thisDb.AuditEntries.AddRange(instances.Select(
            i => new AuditEntry(userId, AuditAction.Submission, programId, i.Id, i.SubmittedAt)
        ));
        await thisDb.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        LogSubmitted(thisLogger, series.Id, instances.Count, programId);
        return SeriesResponse.From(series, instances);
    }
    #endregion
}