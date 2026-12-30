using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.Jobs;
using NightPlanner.Api.Persistence;

namespace NightPlanner.Api.Features.WeatherUpdates;

/// <summary>Endpoint for following a weather update.</summary>
internal static class WeatherUpdateEndpoint
{
    /// <summary>Returns the state of the update.</summary>
    /// <param name="id">Identifier of the update.</param>
    /// <param name="db">Database of the application.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Response 200 with the state of the update, or an error response.</returns>
    private static async Task<Results<Ok<WeatherUpdateResponse>, ProblemHttpResult>> GetAsync(
        Guid id,
        AppDbContext db,
        CancellationToken cancellationToken
    )
    {
        IQueryable<BackgroundJob> updates = db.BackgroundJobs.AsNoTracking().Where(j => j.Id == id && j.Type == JobTypes.WeatherUpdate);
        BackgroundJob? job = await updates.SingleOrDefaultAsync(cancellationToken);
        if(job is null)
        {
            return ProblemResults.NotFound(WeatherUpdateCodes.NotFound, "Weather update", id.ToString());
        }
        return TypedResults.Ok(job.ToResponse());
    }

    /// <summary>Returns the address of an update.</summary>
    /// <param name="id">Identifier of the update.</param>
    /// <returns>The address of an update.</returns>
    public static string PathOf(Guid id)
    {
        return $"/api/weather-updates/{id}";
    }

    /// <summary>Maps the endpoint.</summary>
    /// <param name="app">Builder to which the endpoints are added.</param>
    /// <returns>The same builder, so that calls can be chained.</returns>
    public static IEndpointRouteBuilder MapWeatherUpdate(this IEndpointRouteBuilder app)
    {
        RouteHandlerBuilder endpoint = app.MapGet("/api/weather-updates/{id:guid}", GetAsync);
        endpoint.WithTags("Weather updates");
        endpoint.ProducesProblem(StatusCodes.Status403Forbidden);
        endpoint.ProducesProblem(StatusCodes.Status404NotFound);
        endpoint.RequireAuthorization(policy =>
        {
            policy.RequireRole(Roles.Operator, Roles.Planner);
        });
        return app;
    }
}