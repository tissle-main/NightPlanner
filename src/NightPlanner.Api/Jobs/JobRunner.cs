using System.Data;
using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Common;

namespace NightPlanner.Api.Jobs;

internal sealed partial class JobRunner(
    IServiceScopeFactory thisScopes,
    JobMetrics thisMetrics,
    TimeProvider thisTimeProvider,
    IOptions<JobOptions> thisOptions,
    ILogger<JobRunner> thisLogger
)
{
    #region Static
    [LoggerMessage(Level = LogLevel.Information, Message = "Job {JobId} of type {JobType} finished attempt {Attempt} as {Status} in {ElapsedMs} ms")]
    private static partial void LogFinished(ILogger logger, Guid jobId, string jobType, int attempt, JobStatus status, double elapsedMs);

    [LoggerMessage(Level = LogLevel.Error, Message = "Job {JobId} of type {JobType} failed on attempt {Attempt}")]
    private static partial void LogFailed(ILogger logger, Exception exception, Guid jobId, string jobType, int attempt);

    [LoggerMessage(Level = LogLevel.Information, Message = "Job {JobId} of type {JobType} was cancelled before it started")]
    private static partial void LogCancelled(ILogger logger, Guid jobId, string jobType);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Attempt {Attempt} of job {JobId} was abandoned: another worker has taken the job over")]
    private static partial void LogAbandoned(ILogger logger, int attempt, Guid jobId);

    private static IQueryable<BackgroundJob> Unfinished(AppDbContext db)
    {
        return db.BackgroundJobs.Where(j => j.Status == JobStatus.Queued || j.Status == JobStatus.Running);
    }
    private static async Task<List<string>> FindPartitionsAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        var partitions = Unfinished(db).GroupBy(j => j.PartitionKey).Select(g => new { g.Key, First = g.Min(j => j.Sequence) });
        return await partitions.OrderBy(p => p.First).Select(p => p.Key).ToListAsync(cancellationToken);
    }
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
    private DateTimeOffset NextAttemptAt(int attempts)
    {
        //5, 10, 20 and 40 seconds by default: a short outage must not use up all the attempts.
        return thisTimeProvider.GetUtcNow() + (thisOptions.Value.RetryDelay * Math.Pow(2, attempts - 1));
    }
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