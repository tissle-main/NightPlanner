using Microsoft.Extensions.Options;

namespace NightPlanner.Api.Features.Series.Expire;

internal sealed partial class SeriesExpiryWorker(
    IServiceScopeFactory thisScopes,
    TimeProvider thisTimeProvider,
    IOptions<SeriesOptions> thisOptions,
    ILogger<SeriesExpiryWorker> thisLogger
) : BackgroundService
{
    #region Static
    [LoggerMessage(Level = LogLevel.Error, Message = "The search for missed instances failed; it is repeated after the interval")]
    private static partial void LogSearchFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Missed instances of series {SeriesId} were not processed; it is repeated after the interval")]
    private static partial void LogSeriesFailed(ILogger logger, Exception exception, int seriesId);
    #endregion

    #region Instance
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