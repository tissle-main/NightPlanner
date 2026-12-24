namespace NightPlanner.Api.Jobs;

internal enum JobStatus
{
    Queued,
    Running,
    Completed,
    Failed,
    Cancelled,
}