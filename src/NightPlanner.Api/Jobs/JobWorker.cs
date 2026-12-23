using Microsoft.Extensions.Options;

namespace NightPlanner.Api.Jobs;

internal sealed partial class JobWorker(
    JobRunner thisRunner,
    JobSignal thisSignal,
    IOptions<JobOptions> thisOptions,
    ILogger<JobWorker> thisLogger
) : BackgroundService
{
    #region Static
    [LoggerMessage(Level = LogLevel.Error, Message = "The job queue is unavailable; the next attempt follows after the poll interval")]
    private static partial void LogUnavailable(ILogger logger, Exception exception);
    #endregion

    #region Instance
    private async Task<bool> TryRunNextAsync(CancellationToken cancellationToken)
    {
        try
        {
            bool ran = await thisRunner.RunNextAsync(cancellationToken);
            await thisRunner.RecordQueueSizeAsync(cancellationToken);
            return ran;
        }
        catch(Exception exception) when(!cancellationToken.IsCancellationRequested)
        {
            //Without the database nothing can be recorded. The job stays in the queue and is found again later.
            LogUnavailable(thisLogger, exception);
            return false;
        }
    }
    private async Task WorkAsync(CancellationToken cancellationToken)
    {
        while(!cancellationToken.IsCancellationRequested)
        {
            if(!await TryRunNextAsync(cancellationToken))
            {
                //The timeout covers jobs that were accepted by another instance or left by a stopped one.
                await thisSignal.WaitAsync(thisOptions.Value.PollInterval, cancellationToken);
            }
        }
    }
    #endregion

    #region Base
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.WhenAll(Enumerable.Range(0, thisOptions.Value.Workers).Select(_ => WorkAsync(stoppingToken)));
        }
        catch(OperationCanceledException) when(stoppingToken.IsCancellationRequested)
        {
            //A stop is not a failure: an interrupted job is started again after the restart.
        }
    }
    #endregion
}