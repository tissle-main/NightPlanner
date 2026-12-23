using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NightPlanner.Api.Jobs;
using NightPlanner.Api.Persistence;

namespace NightPlanner.Api.IntegrationTests.Fakes;

internal sealed class OvertakenJobHandler(IServiceScopeFactory thisScopes, AppDbContext thisDb) : IJobHandler
{
    #region Static
    public const string FailingType = "overtaken-failing";
    public const string CompletingType = "overtaken-completing";
    public const string WinnerResult = "\"winner\"";
    #endregion

    #region IJobHandler
    public async Task HandleAsync(BackgroundJob job, CancellationToken cancellationToken)
    {
        //Another worker takes the job over and completes it, as after a lost connection. Only then does this one try to finish.
        await using(AsyncServiceScope scope = thisScopes.CreateAsyncScope())
        {
            AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            BackgroundJob taken = await db.BackgroundJobs.SingleAsync(j => j.Id == job.Id, cancellationToken);
            taken.Start(DateTimeOffset.UtcNow);
            taken.Complete(WinnerResult, DateTimeOffset.UtcNow);
            await db.SaveChangesAsync(cancellationToken);
        }
        if(job.Type == FailingType)
        {
            throw new InvalidOperationException("The connection was lost.");
        }
        job.Complete("\"loser\"", DateTimeOffset.UtcNow);
        await thisDb.SaveChangesAsync(cancellationToken);
    }
    #endregion
}