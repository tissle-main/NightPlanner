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
    private const int ReadShare = 40;
    private const int CompareShare = 60;
    private const int RecordsPerReport = 25_000;
    private const int MinRecordLength = 100;
    public const int MaxRecords = 1_000_000;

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