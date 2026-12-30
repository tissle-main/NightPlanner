using System.Text.Json;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Features.Jobs;
using NightPlanner.Api.Features.Plans;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.Jobs;
using NightPlanner.Api.Persistence;
using NightPlanner.Planning.Strategies;

namespace NightPlanner.Api.Features.Forecasts.Submit;

/// <summary>Endpoint that starts a forecast.</summary>
internal static class SubmitForecastEndpoint
{
    /// <summary>Queue partition of all forecasts, so that they run one at a time.</summary>
    private const string PartitionKey = "forecast";

    /// <summary>Longest horizon, in nights.</summary>
    public const int MaxNights = 30;

    /// <summary>Checks the parameters and puts the forecast into the job queue.</summary>
    /// <param name="db">Database of the application.</param>
    /// <param name="calendar">Finds the current dates of nights.</param>
    /// <param name="queue">Queue of background jobs.</param>
    /// <param name="timeProvider">Source of the current time.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <param name="from">First night; the next one when it is not given.</param>
    /// <param name="nights">Number of nights.</param>
    /// <param name="fairness">Whether programs that lag behind their share get a bonus.</param>
    /// <param name="strategy">Name of the planning strategy.</param>
    /// <returns>Response 202 with the job, or an error response.</returns>
    private static async Task<Results<Accepted<JobResponse>, ProblemHttpResult>> SubmitAsync(
        AppDbContext db,
        NightCalendar calendar,
        JobQueue queue,
        TimeProvider timeProvider,
        CancellationToken cancellationToken,
        DateOnly? from = null,
        int nights = MaxNights,
        bool fairness = true,
        string strategy = PlanningStrategies.Default
    )
    {
        if(nights is < 1 or > MaxNights)
        {
            return ProblemResults.Invalid(
                code: ForecastCodes.NightsInvalid,
                detail: FormattableString.Invariant($"The number of nights must be between 1 and {MaxNights}.")
            );
        }
        if(!PlanningStrategies.Names.Contains(strategy))
        {
            return ProblemResults.Invalid(PlanCodes.StrategyUnknown, $"Strategy must be one of: {string.Join(", ", PlanningStrategies.Names)}.");
        }
        DateTimeOffset now = timeProvider.GetUtcNow();
        DateOnly? firstOpen = await calendar.FindFirstOpenAsync(now, cancellationToken);
        if(from < firstOpen)
        {
            return ProblemResults.Invalid(ForecastCodes.FromInvalid, "The horizon must not start before the current night.");
        }
        DateOnly first = from ?? firstOpen ?? DateOnly.FromDateTime(now.UtcDateTime);
        DateOnly last = DateOnly.FromDayNumber(Math.Min(first.DayNumber + nights - 1, DateOnly.MaxValue.DayNumber));
        if(!await db.Nights.AnyAsync(n => n.Date >= first && n.Date <= last && n.End > now, cancellationToken))
        {
            return ProblemResults.Invalid(ForecastCodes.HorizonEmpty, "There are no nights in the horizon.");
        }
        BackgroundJob job = await queue.EnqueueAsync(
            id: Guid.CreateVersion7(now),
            type: JobTypes.Forecast,
            partitionKey: PartitionKey,
            payload: JsonSerializer.Serialize(new ForecastPayload(first, last, fairness, strategy), JsonSerializerOptions.Web),
            cancellationToken: cancellationToken
        );
        return TypedResults.Accepted(JobsFeature.PathOf(job.Id), JobResponse.From(job));
    }

    /// <summary>Maps the endpoint.</summary>
    /// <param name="app">Builder to which the endpoints are added.</param>
    /// <returns>The same builder, so that calls can be chained.</returns>
    public static IEndpointRouteBuilder MapSubmitForecast(this IEndpointRouteBuilder app)
    {
        RouteHandlerBuilder endpoint = app.MapPost("/api/forecasts", SubmitAsync);
        endpoint.WithTags("Forecasts");
        endpoint.ProducesProblem(StatusCodes.Status403Forbidden);
        endpoint.ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        endpoint.RequireAuthorization(policy =>
        {
            policy.RequireRole(Roles.Planner);
        });
        return app;
    }
}