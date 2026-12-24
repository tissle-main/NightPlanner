using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Persistence;

namespace NightPlanner.Api.Jobs;

internal sealed class JobProgress(AppDbContext thisDb, JobMetrics thisMetrics)
{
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