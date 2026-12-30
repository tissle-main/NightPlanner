using System.Globalization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Features.Plans;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Nights;

namespace NightPlanner.Api.Features.NightConfigurations;

/// <summary>Endpoint for reading the installed instruments of a night.</summary>
internal static class NightConfigurationEndpoint
{
    /// <summary>Address of a configuration, shared by reading and changing.</summary>
    public const string Path = "/api/sites/{siteId:int}/nights/{date}/configuration";

    /// <summary>Returns the configuration of the night.</summary>
    /// <param name="siteId">Identifier of the site.</param>
    /// <param name="date">Date of the night.</param>
    /// <param name="db">Database of the application.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Response 200 with the configuration of the night, or an error response.</returns>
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

    /// <summary>Returns 404 for an unknown night.</summary>
    /// <param name="date">Date of the night.</param>
    /// <returns>The error response.</returns>
    public static ProblemHttpResult NightNotFound(DateOnly date)
    {
        return ProblemResults.NotFound(PlanCodes.NightNotFound, "Night", date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
    }

    /// <summary>Maps the endpoint.</summary>
    /// <param name="app">Builder to which the endpoints are added.</param>
    /// <returns>The same builder, so that calls can be chained.</returns>
    public static IEndpointRouteBuilder MapNightConfiguration(this IEndpointRouteBuilder app)
    {
        RouteHandlerBuilder endpoint = app.MapGet(Path, GetAsync);
        endpoint.WithTags("Night configuration");
        endpoint.ProducesProblem(StatusCodes.Status404NotFound);
        return app;
    }
}