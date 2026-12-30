using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Persistence;

namespace NightPlanner.Api.Jobs;

/// <summary>Reports the progress of a running job.</summary>
/// <param name="thisDb">Database of the application.</param>
/// <param name="thisMetrics">Metrics of background jobs.</param>
internal sealed class JobProgress(AppDbContext thisDb, JobMetrics thisMetrics)
{
    /// <summary>Saves the progress and stops the job when it was cancelled or taken over by another worker.</summary>
    /// <param name="job">Running job.</param>
    /// <param name="done">Completed part of the work.</param>
    /// <param name="total">Whole amount of the work, in the same units as the completed part.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Task that completes when the work is done.</returns>
    /// <exception cref="InvalidOperationException">Another worker has taken the job over.</exception>
    /// <exception cref="JobCancelledException">The cancellation of the job was requested.</exception>
    public async Task ReportAsync(BackgroundJob job, int done, int total, CancellationToken cancellationToken)
    {
        int percent = BackgroundJob.MaxProgress * done / total;
        int attempt = job.Attempts;
        IQueryable<BackgroundJob> own = thisDb.BackgroundJobs.Where(
            j => j.Id == job.Id && j.Status == JobStatus.Running && j.Attempts == attempt
        );
        int updated = await own.ExecuteUpdateAsync(
            setPropertyCalls: s => s.SetProperty(j => j.Progress, percent),
            cancellationToken: cancellationToken
        );
        if(updated == 0)
        {
            throw new InvalidOperationException($"Job {job.Id} has been taken over by another worker.");
        }
        thisMetrics.RecordProgress(job.Type, percent);
        if(await own.AnyAsync(j => j.CancelRequestedAt != null, cancellationToken))
        {
            throw new JobCancelledException();
        }
    }
}