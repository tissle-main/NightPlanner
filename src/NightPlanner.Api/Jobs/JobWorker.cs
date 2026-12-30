using Microsoft.Extensions.Options;

namespace NightPlanner.Api.Jobs;

/// <summary>Runs background jobs while the service is working.</summary>
/// <param name="thisRunner">Runs the jobs.</param>
/// <param name="thisSignal">Wakes up the workers.</param>
/// <param name="thisOptions">Settings of background jobs.</param>
/// <param name="thisLogger">Logger to write to.</param>
internal sealed partial class JobWorker(
    JobRunner thisRunner,
    JobSignal thisSignal,
    IOptions<JobOptions> thisOptions,
    ILogger<JobWorker> thisLogger
) : BackgroundService
{
    #region Static
    /// <summary>Logs that the queue cannot be read.</summary>
    /// <param name="logger">Logger to write to.</param>
    /// <param name="exception">Error that occurred.</param>
    [LoggerMessage(Level = LogLevel.Error, Message = "The job queue is unavailable; the next attempt follows after the poll interval")]
    private static partial void LogUnavailable(ILogger logger, Exception exception);
    #endregion

    #region Instance
    /// <summary>Runs one job and tells whether there was one; a failure of the queue is only logged.</summary>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns><c>true</c> if a job was run; <c>false</c> if there was none or the queue is not available.</returns>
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

    /// <summary>Runs jobs one after another until the service stops.</summary>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Task that completes when the work is done.</returns>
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
    /// <inheritdoc />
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