namespace NightPlanner.Api.Jobs;

/// <summary>Error codes of background jobs.</summary>
internal static class JobCodes
{
    /// <summary>The job has already finished.</summary>
    public const string AlreadyFinished = "job_already_finished";

    /// <summary>The job failed because of an internal error.</summary>
    public const string Failed = "job_failed";

    /// <summary>The job was interrupted and will not be repeated.</summary>
    public const string Interrupted = "job_interrupted";

    /// <summary>Jobs of this type cannot be cancelled.</summary>
    public const string NotCancellable = "job_not_cancellable";

    /// <summary>The job does not exist.</summary>
    public const string NotFound = "job_not_found";
}