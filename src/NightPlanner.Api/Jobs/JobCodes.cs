namespace NightPlanner.Api.Jobs;

internal static class JobCodes
{
    public const string AlreadyFinished = "job_already_finished";
    public const string Failed = "job_failed";
    public const string Interrupted = "job_interrupted";
    public const string NotCancellable = "job_not_cancellable";
    public const string NotFound = "job_not_found";
}