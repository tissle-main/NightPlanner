namespace NightPlanner.Api.Jobs;

/// <summary>Work of one type of job.</summary>
internal interface IJobHandler
{
    /// <summary>Does the job and completes it in the same transaction as its other changes.</summary>
    /// <param name="job">Job to do.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Task that completes when the work is done.</returns>
    public abstract Task HandleAsync(BackgroundJob job, CancellationToken cancellationToken);
}