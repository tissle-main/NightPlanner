using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.Jobs;
using NightPlanner.Api.Persistence;

namespace NightPlanner.Api.Features.WeatherUpdates;

internal static class WeatherUpdateEndpoint
{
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
    public static string PathOf(Guid id)
    {
        return $"/api/weather-updates/{id}";
    }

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