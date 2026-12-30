using System.Data;
using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Common;

namespace NightPlanner.Api.Jobs;

/// <summary>Takes jobs from the queue and runs them.</summary>
/// <param name="thisScopes">Creates a scope of services for each piece of work.</param>
/// <param name="thisMetrics">Metrics of background jobs.</param>
/// <param name="thisTimeProvider">Source of the current time.</param>
/// <param name="thisOptions">Settings of background jobs.</param>
/// <param name="thisLogger">Logger to write to.</param>
internal sealed partial class JobRunner(
    IServiceScopeFactory thisScopes,
    JobMetrics thisMetrics,
    TimeProvider thisTimeProvider,
    IOptions<JobOptions> thisOptions,
    ILogger<JobRunner> thisLogger
)
{
    #region Static
    /// <summary>Logs the end of an attempt.</summary>
    /// <param name="logger">Logger to write to.</param>
    /// <param name="jobId">Identifier of the job.</param>
    /// <param name="jobType">Type of the job.</param>
    /// <param name="attempt">Number of the attempt, starting from one.</param>
    /// <param name="status">Status of the job.</param>
    /// <param name="elapsedMs">Time taken, in milliseconds.</param>
    [LoggerMessage(Level = LogLevel.Information, Message = "Job {JobId} of type {JobType} finished attempt {Attempt} as {Status} in {ElapsedMs} ms")]
    private static partial void LogFinished(ILogger logger, Guid jobId, string jobType, int attempt, JobStatus status, double elapsedMs);

    /// <summary>Logs a failed attempt.</summary>
    /// <param name="logger">Logger to write to.</param>
    /// <param name="exception">Error that occurred.</param>
    /// <param name="jobId">Identifier of the job.</param>
    /// <param name="jobType">Type of the job.</param>
    /// <param name="attempt">Number of the attempt, starting from one.</param>
    [LoggerMessage(Level = LogLevel.Error, Message = "Job {JobId} of type {JobType} failed on attempt {Attempt}")]
    private static partial void LogFailed(ILogger logger, Exception exception, Guid jobId, string jobType, int attempt);

    /// <summary>Logs a job cancelled before its start.</summary>
    /// <param name="logger">Logger to write to.</param>
    /// <param name="jobId">Identifier of the job.</param>
    /// <param name="jobType">Type of the job.</param>
    [LoggerMessage(Level = LogLevel.Information, Message = "Job {JobId} of type {JobType} was cancelled before it started")]
    private static partial void LogCancelled(ILogger logger, Guid jobId, string jobType);

    /// <summary>Logs an attempt whose job was taken over by another worker.</summary>
    /// <param name="logger">Logger to write to.</param>
    /// <param name="attempt">Number of the attempt, starting from one.</param>
    /// <param name="jobId">Identifier of the job.</param>
    [LoggerMessage(Level = LogLevel.Warning, Message = "Attempt {Attempt} of job {JobId} was abandoned: another worker has taken the job over")]
    private static partial void LogAbandoned(ILogger logger, int attempt, Guid jobId);

    /// <summary>Returns the jobs that are waiting or running.</summary>
    /// <param name="db">Database of the application.</param>
    /// <returns>The jobs that are waiting or running.</returns>
    private static IQueryable<BackgroundJob> Unfinished(AppDbContext db)
    {
        return db.BackgroundJobs.Where(j => j.Status == JobStatus.Queued || j.Status == JobStatus.Running);
    }

    /// <summary>Returns the partitions with unfinished jobs, the longest waiting first.</summary>
    /// <param name="db">Database of the application.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The partitions with unfinished jobs, the longest waiting first.</returns>
    private static async Task<List<string>> FindPartitionsAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        var partitions = Unfinished(db).GroupBy(j => j.PartitionKey).Select(g => new { g.Key, First = g.Min(j => j.Sequence) });
        return await partitions.OrderBy(p => p.First).Select(p => p.Key).ToListAsync(cancellationToken);
    }

    /// <summary>Continues the trace of the request that created the job.</summary>
    /// <param name="job">Job that is being done.</param>
    /// <returns>The started activity.</returns>
    private static Activity StartActivity(BackgroundJob job)
    {
        //The logs of the job get the correlation ID of the request that created it.
        Activity activity = new($"job {job.Type}");
        if(job.TraceParent is not null)
        {
            activity.SetParentId(job.TraceParent);
        }
        return activity.Start();
    }
    #endregion

    #region Instance
    /// <summary>Returns the time of the next attempt; the delay doubles every time.</summary>
    /// <param name="attempts">Number of attempts already made.</param>
    /// <returns>The time of the next attempt.</returns>
    private DateTimeOffset NextAttemptAt(int attempts)
    {
        //5, 10, 20 and 40 seconds by default: a short outage must not use up all the attempts.
        return thisTimeProvider.GetUtcNow() + (thisOptions.Value.RetryDelay * Math.Pow(2, attempts - 1));
    }

    /// <summary>Decides what happens to the job after an error; returns false when another worker has taken it over.</summary>
    /// <param name="db">Database of the application.</param>
    /// <param name="jobId">Identifier of the job.</param>
    /// <param name="attempt">Number of the attempt, starting from one.</param>
    /// <param name="exception">Error that occurred.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns><c>true</c> if the result of the attempt was saved; <c>false</c> if another worker has taken the job over.</returns>
    private async Task<bool> TryHandleFailureAsync(
        AppDbContext db,
        Guid jobId,
        int attempt,
        Exception exception,
        CancellationToken cancellationToken
    )
    {
        //The handler has rolled its transaction back, but its changes are still tracked.
        db.ChangeTracker.Clear();
        BackgroundJob job = await db.BackgroundJobs.SingleAsync(j => j.Id == jobId, cancellationToken);
        if(exception is not JobCancelledException)
        {
            LogFailed(thisLogger, exception, job.Id, job.Type, attempt);
        }
        if(!job.IsRunning(attempt))
        {
            return false;
        }
        if(job.CancelRequestedAt is not null)
        {
            //Also after a failure: nobody waits for the next attempt.
            job.Cancel(thisTimeProvider.GetUtcNow());
        }
        else if(exception is DomainException domain)
        {
            //The same input breaks the same rule again.
            job.Fail(domain.Code, domain.Message, thisTimeProvider.GetUtcNow());
        }
        else if(job.HasAttemptsLeft)
        {
            job.Requeue(NextAttemptAt(attempt));
        }
        else
        {
            job.Fail(JobCodes.Failed, "The job failed because of an internal error.", thisTimeProvider.GetUtcNow());
        }
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch(DbUpdateConcurrencyException)
        {
            return false;
        }
    }

    /// <summary>Runs one attempt of the job.</summary>
    /// <param name="services">Services of the application.</param>
    /// <param name="db">Database of the application.</param>
    /// <param name="job">Job that is being done.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Task that completes when the work is done.</returns>
    private async Task RunAsync(IServiceProvider services, AppDbContext db, BackgroundJob job, CancellationToken cancellationToken)
    {
        using Activity activity = StartActivity(job);
        if(job.CancelRequestedAt is not null)
        {
            //The process stopped before the worker could look at the request.
            job.Cancel(thisTimeProvider.GetUtcNow());
            await db.SaveChangesAsync(cancellationToken);
            LogFinished(thisLogger, job.Id, job.Type, job.Attempts, job.Status, elapsedMs: 0);
            return;
        }
        if(!job.HasAttemptsLeft)
        {
            //Every attempt ended together with the process, so the job itself may be what stops it.
            job.Fail(JobCodes.Interrupted, "The job was interrupted too many times.", thisTimeProvider.GetUtcNow());
            await db.SaveChangesAsync(cancellationToken);
            LogFinished(thisLogger, job.Id, job.Type, job.Attempts, job.Status, elapsedMs: 0);
            return;
        }
        if(IsInterruptedForGood())
        {
            job.Fail(JobCodes.Interrupted, "The job was interrupted because the service stopped. Submit it again.", thisTimeProvider.GetUtcNow());
            await db.SaveChangesAsync(cancellationToken);
            LogFinished(thisLogger, job.Id, job.Type, job.Attempts, job.Status, elapsedMs: 0);
            return;
        }
        long started = thisTimeProvider.GetTimestamp();
        job.Start(thisTimeProvider.GetUtcNow());
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch(DbUpdateConcurrencyException)
        {
            //A user cancelled the job after it was read from the queue.
            LogCancelled(thisLogger, job.Id, job.Type);
            return;
        }
        int attempt = job.Attempts;
        try
        {
            IJobHandler handler = services.GetRequiredKeyedService<IJobHandler>(job.Type);
            await handler.HandleAsync(job, cancellationToken);
        }
        catch(Exception exception) when(!cancellationToken.IsCancellationRequested)
        {
            if(!await TryHandleFailureAsync(db, job.Id, attempt, exception, cancellationToken))
            {
                LogAbandoned(thisLogger, attempt, job.Id);
                return;
            }
        }
        db.ChangeTracker.Clear();
        JobStatus status = await db.BackgroundJobs.Where(j => j.Id == job.Id).Select(j => j.Status).SingleAsync(cancellationToken);
        TimeSpan elapsed = thisTimeProvider.GetElapsedTime(started);
        thisMetrics.RecordRun(job.Type, status, elapsed);
        LogFinished(thisLogger, job.Id, job.Type, attempt, status, elapsed.TotalMilliseconds);

        bool IsInterruptedForGood()
        {
            return job.Status == JobStatus.Running && !JobTypes.IsRestartedAfterInterruption(job.Type);
        }
    }

    /// <summary>Runs the next job that is ready and tells whether there was one.</summary>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns><c>true</c> if a job was run; otherwise, <c>false</c>.</returns>
    public async Task<bool> RunNextAsync(CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = thisScopes.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        //The lock belongs to the connection on which the job does all its work. When the process or the connection dies, the server rolls
        //the work back and releases the lock together, so the job can be started again at once and never runs twice at the same time.
        await db.Database.OpenConnectionAsync(cancellationToken);
        foreach(string partitionKey in await FindPartitionsAsync(db, cancellationToken))
        {
            if(!await db.TryLockRunAsync(partitionKey, cancellationToken))
            {
                continue;
            }
            try
            {
                //Read after the lock: another worker may have just finished the job that was the first one.
                IQueryable<BackgroundJob> waiting = Unfinished(db).Where(j => j.PartitionKey == partitionKey).OrderBy(j => j.Sequence);
                BackgroundJob? job = await waiting.FirstOrDefaultAsync(cancellationToken);

                //The jobs after one that waits for its next attempt wait too: the order within a partition is strict.
                if(job?.IsDue(thisTimeProvider.GetUtcNow()) == true)
                {
                    await RunAsync(scope.ServiceProvider, db, job, cancellationToken);
                    return true;
                }
            }
            finally
            {
                if(db.Database.GetDbConnection().State == ConnectionState.Open)
                {
                    await db.UnlockRunAsync(partitionKey);
                }
            }
        }
        return false;
    }

    /// <summary>Records the number of unfinished jobs of every type.</summary>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Task that completes when the work is done.</returns>
    public async Task RecordQueueSizeAsync(CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = thisScopes.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var counts = Unfinished(db).GroupBy(j => j.Type).Select(g => new { g.Key, Count = g.Count() });
        Dictionary<string, int> unfinished = await counts.ToDictionaryAsync(c => c.Key, c => c.Count, cancellationToken);
        foreach(string type in JobTypes.All)
        {
            thisMetrics.RecordQueueSize(type, unfinished.GetValueOrDefault(type));
        }
    }
    #endregion
}