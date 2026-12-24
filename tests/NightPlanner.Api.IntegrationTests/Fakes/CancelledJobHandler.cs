using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NightPlanner.Api.Jobs;
using NightPlanner.Api.Persistence;

namespace NightPlanner.Api.IntegrationTests.Fakes;

internal sealed class CancelledJobHandler(IServiceScopeFactory thisScopes, JobProgress thisProgress) : IJobHandler
{
    #region Static
    public const string StoppingType = "cancelled-stopping";
    public const string FailingType = "cancelled-failing";
    #endregion

    #region IJobHandler
    public async Task HandleAsync(BackgroundJob job, CancellationToken cancellationToken)
    {
        //A user asks to cancel the job while it is running, on another connection.
        await thisProgress.ReportAsync(job, done: 1, total: 4, cancellationToken);
        await using(AsyncServiceScope scope = thisScopes.CreateAsyncScope())
        {
            AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            BackgroundJob requested = await db.BackgroundJobs.SingleAsync(j => j.Id == job.Id, cancellationToken);
            requested.RequestCancel(DateTimeOffset.UtcNow);
            await db.SaveChangesAsync(cancellationToken);
        }
        if(job.Type == FailingType)
        {
            throw new InvalidOperationException("The job failed before it could look at the request.");
        }
        await thisProgress.ReportAsync(job, done: 2, total: 4, cancellationToken);
        throw new InvalidOperationException("The job was not stopped.");
    }
    #endregion
}