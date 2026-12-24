namespace NightPlanner.Api.Jobs;

internal sealed class BackgroundJob(Guid id, string type, string partitionKey, string payload, string? traceParent, DateTimeOffset createdAt)
{
    #region Static
    public const int TypeMaxLength = 32;
    public const int PartitionKeyMaxLength = 64;
    public const int TraceParentMaxLength = 64;
    public const int ErrorCodeMaxLength = 64;
    public const int MaxAttempts = 5;
    public const int MaxProgress = 100;
    #endregion

    #region Instance
    public Guid Id { get; private set; } = id;
    public long Sequence { get; private set; }
    public string Type { get; private set; } = type;
    public string PartitionKey { get; private set; } = partitionKey;
    public string Payload { get; private set; } = payload;
    public string? TraceParent { get; private set; } = traceParent;
    public DateTimeOffset CreatedAt { get; private set; } = createdAt;
    public JobStatus Status { get; private set; } = JobStatus.Queued;
    public int Attempts { get; private set; }
    public int Progress { get; private set; }
    public DateTimeOffset? CancelRequestedAt { get; private set; }
    public DateTimeOffset? StartedAt { get; private set; }
    public DateTimeOffset? RetryAt { get; private set; }
    public DateTimeOffset? FinishedAt { get; private set; }
    public string? Result { get; private set; }
    public string? ErrorCode { get; private set; }
    public string? ErrorMessage { get; private set; }
    public bool HasAttemptsLeft
    {
        get => Attempts < MaxAttempts;
    }

    private void RequireStatus(string action, params ReadOnlySpan<JobStatus> allowed)
    {
        if(!allowed.Contains(Status))
        {
            throw new InvalidOperationException($"Cannot {action} job {Id} in status {Status}.");
        }
    }
    public bool IsRunning(int attempt)
    {
        return Status == JobStatus.Running && Attempts == attempt;
    }
    public bool IsDue(DateTimeOffset now)
    {
        return RetryAt is not DateTimeOffset retryAt || retryAt <= now;
    }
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
    public void Cancel(DateTimeOffset finishedAt)
    {
        RequireStatus("cancel", JobStatus.Queued, JobStatus.Running);
        Status = JobStatus.Cancelled;
        RetryAt = null;
        FinishedAt = finishedAt;
    }
    public void Requeue(DateTimeOffset retryAt)
    {
        RequireStatus("requeue", JobStatus.Running);
        Status = JobStatus.Queued;
        RetryAt = retryAt;
    }
    public void Complete(string result, DateTimeOffset finishedAt)
    {
        RequireStatus("complete", JobStatus.Running);
        Status = JobStatus.Completed;
        Progress = MaxProgress;
        Result = result;
        FinishedAt = finishedAt;
    }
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