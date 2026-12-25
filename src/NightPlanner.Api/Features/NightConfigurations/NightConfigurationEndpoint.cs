using System.Globalization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Features.Plans;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Nights;

namespace NightPlanner.Api.Features.NightConfigurations;

internal static class NightConfigurationEndpoint
{
    public const string Path = "/api/sites/{siteId:int}/nights/{date}/configuration";

    private static async Task<Results<Ok<NightConfigurationResponse>, ProblemHttpResult>> GetAsync(
        int siteId,
        DateOnly date,
        AppDbContext db,
        CancellationToken cancellationToken
    )
    {
        Night? night = await db.Nights.AsNoTracking().SingleOrDefaultAsync(n => n.SiteId == siteId && n.Date == date, cancellationToken);
        if(night is null)
        {
            return NightNotFound(date);
        }
        return TypedResults.Ok(NightConfigurationResponse.From(night));
    }
    public static ProblemHttpResult NightNotFound(DateOnly date)
    {
        return ProblemResults.NotFound(PlanCodes.NightNotFound, "Night", date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
    }

    public static IEndpointRouteBuilder MapNightConfiguration(this IEndpointRouteBuilder app)
    {
        RouteHandlerBuilder endpoint = app.MapGet(Path, GetAsync);
        endpoint.WithTags("Night configuration");
        endpoint.ProducesProblem(StatusCodes.Status404NotFound);
        return app;
    }
}