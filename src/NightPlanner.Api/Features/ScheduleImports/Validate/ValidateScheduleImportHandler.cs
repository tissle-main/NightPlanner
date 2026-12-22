using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Persistence;
using NightPlanner.Planning.ScheduleImports;

namespace NightPlanner.Api.Features.ScheduleImports.Validate;

internal sealed partial class ValidateScheduleImportHandler(
    AppDbContext thisDb,
    TimeProvider thisTimeProvider,
    ILogger<ValidateScheduleImportHandler> thisLogger
)
{
    #region Static
    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Validated an import of {Records} records: {Invalid} invalid, {TelescopeOverlaps} telescope overlaps, "
            + "{InstrumentOverlaps} instrument overlaps, {Duplicates} duplicated blocks, {ElapsedMs} ms"
    )]
    private static partial void LogValidated(
        ILogger logger,
        int records,
        long invalid,
        long telescopeOverlaps,
        long instrumentOverlaps,
        long duplicates,
        double elapsedMs
    );
    #endregion

    #region Instance
    private async Task<ImportReferences> LoadReferencesAsync(IReadOnlyList<ImportRecord> records, CancellationToken cancellationToken)
    {
        IEnumerable<long> requested = records.Select(r => r.BlockId).OfType<long>();
        IEnumerable<long> representable = requested.Where(id => id is >= int.MinValue and <= int.MaxValue);
        int[] blockIds = representable.Select(id => (int)id).Distinct().ToArray();
        return new ImportReferences(
            BlockIds: await thisDb.ObservationBlocks.Where(b => blockIds.Contains(b.Id)).Select(b => b.Id).ToHashSetAsync(cancellationToken),
            TelescopeIds: await thisDb.Telescopes.Select(t => t.Id).ToHashSetAsync(cancellationToken),
            InstrumentIds: await thisDb.Instruments.Select(i => i.Id).ToHashSetAsync(cancellationToken)
        );
    }
    public async Task<ImportReportResponse> HandleAsync(IReadOnlyList<ImportRecord> records, int limit, CancellationToken cancellationToken)
    {
        ImportReferences known = await LoadReferencesAsync(records, cancellationToken);

        long started = thisTimeProvider.GetTimestamp();
        ImportReport report = ScheduleImportChecker.Check(records, known, limit);
        TimeSpan elapsed = thisTimeProvider.GetElapsedTime(started);

        LogValidated(
            logger: thisLogger,
            records: report.RecordCount,
            invalid: report.InvalidRecords.Total,
            telescopeOverlaps: report.TelescopeOverlaps.Total,
            instrumentOverlaps: report.InstrumentOverlaps.Total,
            duplicates: report.Duplicates.Total,
            elapsedMs: elapsed.TotalMilliseconds
        );
        return report.ToResponse(elapsed);
    }
    #endregion
}