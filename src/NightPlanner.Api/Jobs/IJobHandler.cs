namespace NightPlanner.Api.Jobs;

internal interface IJobHandler
{
    public abstract Task HandleAsync(BackgroundJob job, CancellationToken cancellationToken);
}