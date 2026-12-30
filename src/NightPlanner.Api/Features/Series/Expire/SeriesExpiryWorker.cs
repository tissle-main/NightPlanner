using Microsoft.Extensions.Options;

namespace NightPlanner.Api.Features.Series.Expire;

/// <summary>Looks for missed instances of series at regular intervals.</summary>
/// <param name="thisScopes">Creates a scope of services for each piece of work.</param>
/// <param name="thisTimeProvider">Source of the current time.</param>
/// <param name="thisOptions">Settings of series.</param>
/// <param name="thisLogger">Logger to write to.</param>
internal sealed partial class SeriesExpiryWorker(
    IServiceScopeFactory thisScopes,
    TimeProvider thisTimeProvider,
    IOptions<SeriesOptions> thisOptions,
    ILogger<SeriesExpiryWorker> thisLogger
) : BackgroundService
{
    #region Static
    /// <summary>Logs a failed search.</summary>
    /// <param name="logger">Logger to write to.</param>
    /// <param name="exception">Error that occurred.</param>
    [LoggerMessage(Level = LogLevel.Error, Message = "The search for missed instances failed; it is repeated after the interval")]
    private static partial void LogSearchFailed(ILogger logger, Exception exception);

    /// <summary>Logs a series that could not be processed.</summary>
    /// <param name="logger">Logger to write to.</param>
    /// <param name="exception">Error that occurred.</param>
    /// <param name="seriesId">Identifier of the series.</param>
    [LoggerMessage(Level = LogLevel.Error, Message = "Missed instances of series {SeriesId} were not processed; it is repeated after the interval")]
    private static partial void LogSeriesFailed(ILogger logger, Exception exception, int seriesId);
    #endregion

    #region Instance
    /// <summary>Returns the series to process; empty after a failure.</summary>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The series to process; empty after a failure.</returns>
    private async Task<IReadOnlyList<int>> FindDueAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using AsyncServiceScope scope = thisScopes.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<SeriesExpiryHandler>().FindDueAsync(cancellationToken);
        }
        catch(Exception exception) when(!cancellationToken.IsCancellationRequested)
        {
            LogSearchFailed(thisLogger, exception);
            return [];
        }
    }

    /// <summary>Processes one series; a failure is only logged.</summary>
    /// <param name="seriesId">Identifier of the series.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Task that completes when the work is done.</returns>
    private async Task ExpireAsync(int seriesId, CancellationToken cancellationToken)
    {
        try
        {
            await using AsyncServiceScope scope = thisScopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<SeriesExpiryHandler>().HandleAsync(seriesId, cancellationToken);
        }
        catch(Exception exception) when(!cancellationToken.IsCancellationRequested)
        {
            //One series must not stop the others.
            LogSeriesFailed(thisLogger, exception, seriesId);
        }
    }
    #endregion

    #region Base
    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using PeriodicTimer timer = new(thisOptions.Value.ExpiryInterval, thisTimeProvider);
        try
        {
            do
            {
                foreach(int seriesId in await FindDueAsync(stoppingToken))
                {
                    await ExpireAsync(seriesId, stoppingToken);
                }
            }
            while(await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch(OperationCanceledException) when(stoppingToken.IsCancellationRequested)
        {
            //A stop is not a failure: what is left is found again after the restart.
        }
    }
    #endregion
}