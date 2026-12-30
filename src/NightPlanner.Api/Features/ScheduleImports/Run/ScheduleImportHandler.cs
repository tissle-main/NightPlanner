using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;
using NightPlanner.Api.Jobs;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Common;
using NightPlanner.Planning.ScheduleImports;
using HttpJsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace NightPlanner.Api.Features.ScheduleImports.Run;

/// <summary>Runs an import as a background job.</summary>
/// <param name="thisDb">Database of the application.</param>
/// <param name="thisFiles">Store of the uploaded files.</param>
/// <param name="thisArchive">Archive of past observations.</param>
/// <param name="thisScopes">Creates a scope of services for each piece of work.</param>
/// <param name="thisJson">Settings for reading JSON.</param>
/// <param name="thisTimeProvider">Source of the current time.</param>
/// <param name="thisLogger">Logger to write to.</param>
internal sealed partial class ScheduleImportHandler(
    AppDbContext thisDb,
    ImportFileStore thisFiles,
    ArchiveStore thisArchive,
    IServiceScopeFactory thisScopes,
    IOptions<HttpJsonOptions> thisJson,
    TimeProvider thisTimeProvider,
    ILogger<ScheduleImportHandler> thisLogger
) : IJobHandler
{
    #region Static
    /// <summary>Progress after the file is read, in percent.</summary>
    private const int ReadShare = 40;

    /// <summary>Progress after the comparison with the archive, in percent.</summary>
    private const int CompareShare = 60;

    /// <summary>Number of records between two progress reports.</summary>
    private const int RecordsPerReport = 25_000;

    /// <summary>Estimated length of a short record, used to predict the number of records.</summary>
    private const int MinRecordLength = 100;

    /// <summary>Largest number of records in a file.</summary>
    public const int MaxRecords = 1_000_000;

    /// <summary>Logs the totals and timing of an import.</summary>
    /// <param name="logger">Logger to write to.</param>
    /// <param name="jobId">Identifier of the job.</param>
    /// <param name="policy">Name of the policy for conflicts.</param>
    /// <param name="records">Number of records.</param>
    /// <param name="saved">Number of saved records.</param>
    /// <param name="alreadyArchived">Number of records that were already in the archive.</param>
    /// <param name="readMs">Time of reading the file, in milliseconds.</param>
    /// <param name="checkMs">Time of comparing with the archive, in milliseconds.</param>
    /// <param name="writeMs">Time of saving, in milliseconds.</param>
    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Import {JobId} with policy {Policy}: {Records} records, {Saved} saved, {AlreadyArchived} already archived, "
            + "read in {ReadMs} ms, checked in {CheckMs} ms, written in {WriteMs} ms"
    )]
    private static partial void LogImported(
        ILogger logger,
        Guid jobId,
        string policy,
        int records,
        int saved,
        int alreadyArchived,
        double readMs,
        double checkMs,
        double writeMs
    );
    #endregion

    #region Instance
    /// <summary>Loads the identifiers that records may refer to.</summary>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The known identifiers.</returns>
    private async Task<ImportReferences> LoadReferencesAsync(CancellationToken cancellationToken)
    {
        //The size is known in advance: a set of a million that grows by doubling leaves as much garbage as it holds.
        HashSet<int> blockIds = new(await thisDb.ObservationBlocks.CountAsync(cancellationToken));
        await foreach(int blockId in StoredBlockIds().WithCancellation(cancellationToken))
        {
            blockIds.Add(blockId);
        }
        return new ImportReferences(
            BlockIds: blockIds,
            TelescopeIds: await thisDb.Telescopes.Select(t => t.Id).ToHashSetAsync(cancellationToken),
            InstrumentIds: await thisDb.Instruments.Select(i => i.Id).ToHashSetAsync(cancellationToken)
        );

        IAsyncEnumerable<int> StoredBlockIds()
        {
            return thisDb.ObservationBlocks.Select(b => b.Id).AsAsyncEnumerable();
        }
    }

    /// <summary>Reads the file and checks every record.</summary>
    /// <param name="job">Job that is being done.</param>
    /// <param name="limit">Largest number of items in each list of the report.</param>
    /// <param name="progress">Reports the progress of the job.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The checked records.</returns>
    /// <exception cref="DomainException">The file is missing, is not valid JSON or has too many records.</exception>
    private async Task<ImportCollector> ReadAsync(BackgroundJob job, int limit, JobProgress progress, CancellationToken cancellationToken)
    {
        await using FileStream file = thisFiles.Open(job.Id) ?? throw new DomainException(
            code: ScheduleImportCodes.FileMissing,
            message: "The file of the import is no longer available. Submit it again."
        );
        ImportReferences known = await LoadReferencesAsync(cancellationToken);
        int expectedCount = (int)Math.Min(MaxRecords, file.Length / MinRecordLength);
        ImportCollector collector = new(known, limit, thisTimeProvider.GetUtcNow(), expectedCount);
        try
        {
            await foreach(ImportRecord record in ImportFileReader.ReadAsync(file, thisJson.Value.SerializerOptions, cancellationToken))
            {
                collector.Add(record);
                if(collector.RecordCount > MaxRecords)
                {
                    throw new DomainException(
                        code: ScheduleImportCodes.SizeInvalid,
                        message: FormattableString.Invariant($"An import must contain at most {MaxRecords} records.")
                    );
                }
                if(IsReportDue(collector.RecordCount))
                {
                    int percent = (int)(ReadShare * file.Position / file.Length);
                    await progress.ReportAsync(job, percent, BackgroundJob.MaxProgress, cancellationToken);
                }
            }
        }
        catch(JsonException exception)
        {
            throw new DomainException(ScheduleImportCodes.JsonInvalid, $"The file is neither a JSON array nor NDJSON: {exception.Message}");
        }
        return collector;

        static bool IsReportDue(int recordCount)
        {
            return recordCount % RecordsPerReport == 0;
        }
    }

    /// <summary>Compares the records with the archive and chooses what to save.</summary>
    /// <param name="job">Job that is being done.</param>
    /// <param name="collector">Checked records of the file.</param>
    /// <param name="payload">Parameters of the job.</param>
    /// <param name="progress">Reports the progress of the job.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The records to save with the found conflicts.</returns>
    private async Task<ArchiveImportResult> SelectAsync(
        BackgroundJob job,
        ImportCollector collector,
        ImportPayload payload,
        JobProgress progress,
        CancellationToken cancellationToken
    )
    {
        ArchiveImport import = new(collector, payload.Limit);
        if(collector.Valid.Count > 0)
        {
            const int Steps = 4;
            DateTimeOffset start = collector.Valid.Min(a => a.Start);
            DateTimeOffset end = collector.Valid.Max(a => a.End);
            await import.CompareBlocksAsync(thisArchive.ReadByBlock(), cancellationToken);
            await ReportStepAsync(1);
            await import.CompareTelescopesAsync(thisArchive.ReadByTelescope(start, end), cancellationToken);
            await ReportStepAsync(2);
            await import.CompareInstrumentsAsync(thisArchive.ReadByInstrument(start, end), cancellationToken);
            await ReportStepAsync(3);

            Task ReportStepAsync(int step)
            {
                int percent = ReadShare + ((CompareShare - ReadShare) * step / Steps);
                return progress.ReportAsync(job, percent, BackgroundJob.MaxProgress, cancellationToken);
            }
        }
        ArchiveImportResult result = import.Select(ImportPolicies.Find(payload.Policy)!.Value);
        await progress.ReportAsync(job, CompareShare, BackgroundJob.MaxProgress, cancellationToken);
        return result;
    }

    /// <summary>Runs all the steps of the import.</summary>
    /// <param name="job">Job that is being done.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Task that completes when the work is done.</returns>
    private async Task ImportAsync(BackgroundJob job, CancellationToken cancellationToken)
    {
        ImportPayload payload = JsonSerializer.Deserialize<ImportPayload>(job.Payload, JsonSerializerOptions.Web)!;

        //A connection of its own: the one of the job is busy with the copy, and its transaction would hide the progress from everyone else.
        await using AsyncServiceScope scope = thisScopes.CreateAsyncScope();
        JobProgress progress = scope.ServiceProvider.GetRequiredService<JobProgress>();
        long started = thisTimeProvider.GetTimestamp();
        ImportCollector collector = await ReadAsync(job, payload.Limit, progress, cancellationToken);
        long read = thisTimeProvider.GetTimestamp();
        ArchiveImportResult result = await SelectAsync(job, collector, payload, progress, cancellationToken);
        long compared = thisTimeProvider.GetTimestamp();

        await using IDbContextTransaction transaction = await thisDb.Database.BeginTransactionAsync(cancellationToken);
        ArraySegment<ImportedAssignment> kept = result.Kept;
        int written = 0;
        while(written < kept.Count)
        {
            //The foreign keys are checked at the end of every copy, so the parts keep the progress honest and a cancellation quick.
            ArraySegment<ImportedAssignment> part = kept.Slice(written, Math.Min(RecordsPerReport, kept.Count - written));
            await thisArchive.CopyAsync(part, cancellationToken);
            written += part.Count;
            int percent = CompareShare + (int)((BackgroundJob.MaxProgress - CompareShare) * (long)written / kept.Count);
            await progress.ReportAsync(job, percent, BackgroundJob.MaxProgress, cancellationToken);
        }
        ScheduleImportResult response = result.ToResult(payload.Policy, thisTimeProvider.GetElapsedTime(read, compared));
        job.Complete(JsonSerializer.Serialize(response, JsonSerializerOptions.Web), thisTimeProvider.GetUtcNow());
        await thisDb.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        double readMs = thisTimeProvider.GetElapsedTime(started, read).TotalMilliseconds;
        double checkMs = thisTimeProvider.GetElapsedTime(read, compared).TotalMilliseconds;
        double writeMs = thisTimeProvider.GetElapsedTime(compared).TotalMilliseconds;
        LogImported(
            logger: thisLogger,
            jobId: job.Id,
            policy: payload.Policy,
            records: collector.RecordCount,
            saved: kept.Count,
            alreadyArchived: result.AlreadyArchivedCount,
            readMs: readMs,
            checkMs: checkMs,
            writeMs: writeMs
        );
    }
    #endregion

    #region IJobHandler
    /// <inheritdoc />
    public async Task HandleAsync(BackgroundJob job, CancellationToken cancellationToken)
    {
        try
        {
            await ImportAsync(job, cancellationToken);
        }
        catch(Exception exception) when(exception is DomainException or JobCancelledException)
        {
            thisFiles.Delete(job.Id);
            throw;
        }

        //After any other failure the file stays: the next attempt reads it again.
        thisFiles.Delete(job.Id);
    }
    #endregion
}