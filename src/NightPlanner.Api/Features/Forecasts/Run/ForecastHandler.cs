using System.Text.Json;
using NightPlanner.Api.Jobs;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Common;
using NightPlanner.Planning.Forecasting;

namespace NightPlanner.Api.Features.Forecasts.Run;

/// <summary>Runs a forecast as a background job.</summary>
/// <param name="thisDb">Database of the application.</param>
/// <param name="thisLoader">Loader of the planning data.</param>
/// <param name="thisProgress">Reports the progress of the job.</param>
/// <param name="thisTimeProvider">Source of the current time.</param>
/// <param name="thisLogger">Logger to write to.</param>
internal sealed partial class ForecastHandler(
    AppDbContext thisDb,
    ForecastLoader thisLoader,
    JobProgress thisProgress,
    TimeProvider thisTimeProvider,
    ILogger<ForecastHandler> thisLogger
) : IJobHandler
{
    #region Static
    /// <summary>Logs the totals and timing of a forecast.</summary>
    /// <param name="logger">Logger to write to.</param>
    /// <param name="jobId">Identifier of the job.</param>
    /// <param name="nights">Number of nights.</param>
    /// <param name="fairness">Whether programs that lag behind their share get a bonus.</param>
    /// <param name="planValue">Value of the plan.</param>
    /// <param name="maxShareDeviation">Largest difference between the target and actual shares of a program.</param>
    /// <param name="loadMs">Time of loading the data, in milliseconds.</param>
    /// <param name="planMs">Time of planning, in milliseconds.</param>
    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Forecast {JobId} of {Nights} nights, fairness {Fairness}: value {PlanValue}, share deviation {MaxShareDeviation}, "
            + "loaded in {LoadMs} ms, planned in {PlanMs} ms"
    )]
    private static partial void LogForecast(
        ILogger logger,
        Guid jobId,
        int nights,
        bool fairness,
        decimal planValue,
        decimal maxShareDeviation,
        double loadMs,
        double planMs
    );
    #endregion

    #region IJobHandler
    /// <inheritdoc />
    public async Task HandleAsync(BackgroundJob job, CancellationToken cancellationToken)
    {
        ForecastPayload payload = JsonSerializer.Deserialize<ForecastPayload>(job.Payload, JsonSerializerOptions.Web)!;
        long started = thisTimeProvider.GetTimestamp();
        ForecastInput input = await thisLoader.LoadAsync(payload, thisTimeProvider.GetUtcNow(), cancellationToken);
        if(input.Nights.Count == 0)
        {
            //The nights can end while the job waits in the queue.
            throw new DomainException(ForecastCodes.HorizonEmpty, "There are no nights left in the horizon.", DomainErrorKind.Conflict);
        }
        long loaded = thisTimeProvider.GetTimestamp();
        HorizonForecaster forecaster = new(input);
        List<ForecastNightPlan> nights = [];
        foreach(ForecastNightPlan night in forecaster.Run(cancellationToken))
        {
            nights.Add(night);
            await thisProgress.ReportAsync(job, nights.Count, input.Nights.Count, cancellationToken);
        }
        ForecastResult result = forecaster.Summarize().ToResult(payload, nights);
        job.Complete(JsonSerializer.Serialize(result, JsonSerializerOptions.Web), thisTimeProvider.GetUtcNow());
        await thisDb.SaveChangesAsync(cancellationToken);
        double loadMs = thisTimeProvider.GetElapsedTime(started, loaded).TotalMilliseconds;
        double planMs = thisTimeProvider.GetElapsedTime(loaded).TotalMilliseconds;
        LogForecast(
            logger: thisLogger,
            jobId: job.Id,
            nights: nights.Count,
            fairness: payload.Fairness,
            planValue: result.PlanValue,
            maxShareDeviation: result.MaxShareDeviation,
            loadMs: loadMs,
            planMs: planMs
        );
    }
    #endregion
}