using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Persistence;
using NightPlanner.Planning.ScheduleImports;

namespace NightPlanner.Api.Features.ScheduleImports.Validate;

/// <summary>Checks a schedule against the existing blocks, telescopes and instruments.</summary>
/// <param name="thisDb">Database of the application.</param>
/// <param name="thisTimeProvider">Source of the current time.</param>
/// <param name="thisLogger">Logger to write to.</param>
internal sealed partial class ValidateScheduleImportHandler(
    AppDbContext thisDb,
    TimeProvider thisTimeProvider,
    ILogger<ValidateScheduleImportHandler> thisLogger
)
{
    #region Static
    /// <summary>Logs the totals and timing of a check.</summary>
    /// <param name="logger">Logger to write to.</param>
    /// <param name="records">Number of records.</param>
    /// <param name="invalid">Number of records with errors.</param>
    /// <param name="telescopeOverlaps">Number of overlaps on the same telescope.</param>
    /// <param name="instrumentOverlaps">Number of overlaps of the same instrument on different telescopes.</param>
    /// <param name="duplicates">Number of blocks that occur more than once.</param>
    /// <param name="elapsedMs">Time taken, in milliseconds.</param>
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
    /// <summary>Loads the identifiers that the records refer to and that exist.</summary>
    /// <param name="records">Records to check.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The known identifiers.</returns>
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

    /// <summary>Checks the records and returns the report.</summary>
    /// <param name="records">Records to check.</param>
    /// <param name="limit">Largest number of items in each list of the report.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The report on the records.</returns>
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