namespace NightPlanner.Api.Jobs;

/// <summary>Job stored in the queue.</summary>
/// <param name="id">Identifier of the job.</param>
/// <param name="type">Type that determines the handler.</param>
/// <param name="partitionKey">Key of the partition.</param>
/// <param name="payload">Parameters of the job in JSON.</param>
/// <param name="traceParent">Trace of the request that created the job.</param>
/// <param name="createdAt">Moment when the job was added.</param>
/// <remarks>The jobs of one partition run one at a time in the order in which they were added.</remarks>
internal sealed class BackgroundJob(Guid id, string type, string partitionKey, string payload, string? traceParent, DateTimeOffset createdAt)
{
    #region Static
    /// <summary>Longest type, in characters.</summary>
    public const int TypeMaxLength = 32;

    /// <summary>Longest partition key, in characters.</summary>
    public const int PartitionKeyMaxLength = 64;

    /// <summary>Longest trace identifier, in characters.</summary>
    public const int TraceParentMaxLength = 64;

    /// <summary>Longest error code, in characters.</summary>
    public const int ErrorCodeMaxLength = 64;

    /// <summary>Number of attempts after which the job fails.</summary>
    public const int MaxAttempts = 5;

    /// <summary>Progress of a completed job, in percent.</summary>
    public const int MaxProgress = 100;
    #endregion

    #region Instance
    /// <summary>Identifier of the job.</summary>
    public Guid Id { get; private set; } = id;

    /// <summary>Number assigned by the database that sets the order of jobs.</summary>
    public long Sequence { get; private set; }

    /// <summary>Type that determines the handler.</summary>
    public string Type { get; private set; } = type;

    /// <summary>Key of the partition.</summary>
    public string PartitionKey { get; private set; } = partitionKey;

    /// <summary>Parameters of the job in JSON.</summary>
    public string Payload { get; private set; } = payload;

    /// <summary>Trace of the request that created the job.</summary>
    public string? TraceParent { get; private set; } = traceParent;

    /// <summary>Moment when the job was added.</summary>
    public DateTimeOffset CreatedAt { get; private set; } = createdAt;

    /// <summary>Current status.</summary>
    public JobStatus Status { get; private set; } = JobStatus.Queued;

    /// <summary>Number of started attempts.</summary>
    public int Attempts { get; private set; }

    /// <summary>Completed part of the current attempt, in percent.</summary>
    public int Progress { get; private set; }

    /// <summary>Moment when the cancellation was requested.</summary>
    public DateTimeOffset? CancelRequestedAt { get; private set; }

    /// <summary>Start of the last attempt.</summary>
    public DateTimeOffset? StartedAt { get; private set; }

    /// <summary>Moment before which the job must not be started again.</summary>
    public DateTimeOffset? RetryAt { get; private set; }

    /// <summary>Moment when the job finished in any way.</summary>
    public DateTimeOffset? FinishedAt { get; private set; }

    /// <summary>Result of a completed job in JSON.</summary>
    public string? Result { get; private set; }

    /// <summary>Machine-readable code of the error.</summary>
    public string? ErrorCode { get; private set; }

    /// <summary>Explanation of the error for the user.</summary>
    public string? ErrorMessage { get; private set; }

    /// <summary>Whether the job can be started again.</summary>
    public bool HasAttemptsLeft
    {
        get => Attempts < MaxAttempts;
    }

    /// <summary>Throws unless the job is in one of the allowed statuses.</summary>
    /// <param name="action">Name of the action for the error message.</param>
    /// <param name="allowed">Statuses in which the action is possible.</param>
    /// <exception cref="InvalidOperationException">The job is in another status.</exception>
    private void RequireStatus(string action, params ReadOnlySpan<JobStatus> allowed)
    {
        if(!allowed.Contains(Status))
        {
            throw new InvalidOperationException($"Cannot {action} job {Id} in status {Status}.");
        }
    }

    /// <summary>Tells whether this attempt is still the current one.</summary>
    /// <param name="attempt">Number of the attempt, starting from one.</param>
    /// <returns><c>true</c> if this attempt is still the current one; otherwise, <c>false</c>.</returns>
    public bool IsRunning(int attempt)
    {
        return Status == JobStatus.Running && Attempts == attempt;
    }

    /// <summary>Tells whether the job can be started now.</summary>
    /// <param name="now">Current time, UTC.</param>
    /// <returns><c>true</c> if the job can be started now; otherwise, <c>false</c>.</returns>
    public bool IsDue(DateTimeOffset now)
    {
        return RetryAt is not DateTimeOffset retryAt || retryAt <= now;
    }

    /// <summary>Starts the next attempt.</summary>
    /// <param name="startedAt">Start of the attempt.</param>
    /// <exception cref="InvalidOperationException">The job has already finished.</exception>
    public void Start(DateTimeOffset startedAt)
    {
        //A running job is started again when the process that ran it has stopped.
        RequireStatus("start", JobStatus.Queued, JobStatus.Running);
        Status = JobStatus.Running;
        StartedAt = startedAt;
        RetryAt = null;
        Progress = 0;
        Attempts++;
    }

    /// <summary>Cancels a waiting job or asks a running one to stop.</summary>
    /// <param name="now">Current time, UTC.</param>
    /// <exception cref="InvalidOperationException">The job has already finished.</exception>
    public void RequestCancel(DateTimeOffset now)
    {
        //A running job is stopped by its own worker, which looks at the request between the steps of the job.
        RequireStatus("cancel", JobStatus.Queued, JobStatus.Running);
        CancelRequestedAt ??= now;
        if(Status == JobStatus.Queued)
        {
            Cancel(now);
        }
    }

    /// <summary>Finishes the job as cancelled.</summary>
    /// <param name="finishedAt">Moment when the job finished.</param>
    /// <exception cref="InvalidOperationException">The job has already finished.</exception>
    public void Cancel(DateTimeOffset finishedAt)
    {
        RequireStatus("cancel", JobStatus.Queued, JobStatus.Running);
        Status = JobStatus.Cancelled;
        RetryAt = null;
        FinishedAt = finishedAt;
    }

    /// <summary>Returns the job to the queue for another attempt.</summary>
    /// <param name="retryAt">Moment before which the job must not be started again.</param>
    /// <exception cref="InvalidOperationException">The job is not running.</exception>
    public void Requeue(DateTimeOffset retryAt)
    {
        RequireStatus("requeue", JobStatus.Running);
        Status = JobStatus.Queued;
        RetryAt = retryAt;
    }

    /// <summary>Finishes the job with a result.</summary>
    /// <param name="result">Result in JSON.</param>
    /// <param name="finishedAt">Moment when the job finished.</param>
    /// <exception cref="InvalidOperationException">The job is not running.</exception>
    public void Complete(string result, DateTimeOffset finishedAt)
    {
        RequireStatus("complete", JobStatus.Running);
        Status = JobStatus.Completed;
        Progress = MaxProgress;
        Result = result;
        FinishedAt = finishedAt;
    }

    /// <summary>Finishes the job with an error.</summary>
    /// <param name="errorCode">Machine-readable code of the error.</param>
    /// <param name="errorMessage">Explanation of the error for the user.</param>
    /// <param name="finishedAt">Moment when the job finished.</param>
    /// <exception cref="InvalidOperationException">The job is not running.</exception>
    public void Fail(string errorCode, string errorMessage, DateTimeOffset finishedAt)
    {
        RequireStatus("fail", JobStatus.Running);
        Status = JobStatus.Failed;
        ErrorCode = errorCode;
        ErrorMessage = errorMessage;
        FinishedAt = finishedAt;
    }
    #endregion
}