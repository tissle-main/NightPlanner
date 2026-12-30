using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NightPlanner.Api.Jobs;
using NightPlanner.Api.Persistence;

namespace NightPlanner.Api.Features.ScheduleImports;

/// <summary>Keeps uploaded files on disk until their jobs are done.</summary>
/// <param name="thisDb">Database of the application.</param>
/// <param name="thisOptions">Settings of imports.</param>
/// <param name="thisTimeProvider">Source of the current time.</param>
/// <param name="thisLogger">Logger to write to.</param>
internal sealed partial class ImportFileStore(
    AppDbContext thisDb,
    IOptions<ImportOptions> thisOptions,
    TimeProvider thisTimeProvider,
    ILogger<ImportFileStore> thisLogger
)
{
    #region Static
    /// <summary>Extension of the stored files.</summary>
    private const string Extension = ".import";

    /// <summary>Size of the file buffer, in bytes.</summary>
    private const int BufferSize = 128 * 1024;

    /// <summary>Age after which a file without a job is considered abandoned.</summary>
    private static readonly TimeSpan MaxUploadTime = TimeSpan.FromDays(1);

    /// <summary>Logs a file that could not be deleted.</summary>
    /// <param name="logger">Logger to write to.</param>
    /// <param name="exception">Error that occurred.</param>
    /// <param name="jobId">Identifier of the job.</param>
    [LoggerMessage(Level = LogLevel.Warning, Message = "The file of import {JobId} could not be deleted; a later import deletes it")]
    private static partial void LogNotDeleted(ILogger logger, Exception exception, Guid jobId);
    #endregion

    #region Instance
    /// <summary>Returns the path of the file of a job.</summary>
    /// <param name="jobId">Identifier of the job.</param>
    /// <returns>The path of the file of a job.</returns>
    private string PathOf(Guid jobId)
    {
        return Path.Combine(thisOptions.Value.Directory, jobId.ToString("N", CultureInfo.InvariantCulture) + Extension);
    }

    /// <summary>Saves the content; an incomplete file is deleted.</summary>
    /// <param name="jobId">Identifier of the job.</param>
    /// <param name="content">Content of the file.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Task that completes when the work is done.</returns>
    public async Task SaveAsync(Guid jobId, Stream content, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(thisOptions.Value.Directory);
        try
        {
            await using FileStream file = new(PathOf(jobId), FileMode.CreateNew, FileAccess.Write, FileShare.None, BufferSize, useAsync: true);
            await content.CopyToAsync(file, cancellationToken);
        }
        catch
        {
            Delete(jobId);
            throw;
        }
    }

    /// <summary>Opens the file of a job, or returns null when there is none.</summary>
    /// <param name="jobId">Identifier of the job.</param>
    /// <returns>Stream for reading the file, or null when there is none.</returns>
    public FileStream? Open(Guid jobId)
    {
        try
        {
            return new FileStream(PathOf(jobId), FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize, useAsync: true);
        }
        catch(Exception exception) when(exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    /// <summary>Deletes the file of a job if there is one; a failure is only logged.</summary>
    /// <param name="jobId">Identifier of the job.</param>
    public void Delete(Guid jobId)
    {
        try
        {
            File.Delete(PathOf(jobId));
        }
        catch(DirectoryNotFoundException)
        {
            //Nothing to delete, like a missing file.
        }
        catch(Exception exception) when(exception is IOException or UnauthorizedAccessException)
        {
            //The outcome of the import must not depend on a file that something else still holds.
            LogNotDeleted(thisLogger, exception, jobId);
        }
    }

    /// <summary>Deletes the files that no job needs any more.</summary>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Task that completes when the work is done.</returns>
    public async Task DeleteAbandonedAsync(CancellationToken cancellationToken)
    {
        //A job that was cancelled in the queue or interrupted never gets to delete its own file. A file without a job belongs to an upload:
        //another request may still be writing it, unless it is so old that the service must have stopped in the middle.
        DirectoryInfo directory = new(thisOptions.Value.Directory);
        if(!directory.Exists)
        {
            return;
        }
        DateTimeOffset oldestUpload = thisTimeProvider.GetUtcNow() - MaxUploadTime;
        Dictionary<Guid, bool> isOldByJob = [];
        foreach(FileInfo file in directory.EnumerateFiles($"*{Extension}"))
        {
            if(Guid.TryParseExact(Path.GetFileNameWithoutExtension(file.Name), "N", out Guid jobId))
            {
                isOldByJob.Add(jobId, file.LastWriteTimeUtc < oldestUpload.UtcDateTime);
            }
        }
        Guid[] stored = isOldByJob.Keys.ToArray();
        IQueryable<BackgroundJob> jobs = thisDb.BackgroundJobs.Where(j => stored.Contains(j.Id));
        Dictionary<Guid, JobStatus> statuses = await jobs.ToDictionaryAsync(j => j.Id, j => j.Status, cancellationToken);
        foreach((Guid jobId, bool isOld) in isOldByJob)
        {
            bool isAbandoned = statuses.TryGetValue(jobId, out JobStatus status) ? status is not (JobStatus.Queued or JobStatus.Running) : isOld;
            if(isAbandoned)
            {
                Delete(jobId);
            }
        }
    }
    #endregion
}