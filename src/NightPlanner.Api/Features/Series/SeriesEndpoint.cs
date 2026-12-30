using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Series;

namespace NightPlanner.Api.Features.Series;

/// <summary>Endpoint for reading a series.</summary>
internal static class SeriesEndpoint
{
    /// <summary>Returns the series with its instances.</summary>
    /// <param name="id">Identifier of the series.</param>
    /// <param name="db">Database of the application.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Response 200 with the series, or an error response.</returns>
    private static async Task<Results<Ok<SeriesResponse>, ProblemHttpResult>> GetAsync(
        int id,
        AppDbContext db,
        CancellationToken cancellationToken
    )
    {
        CadenceSeries? series = await db.CadenceSeries.AsNoTracking().SingleOrDefaultAsync(s => s.Id == id, cancellationToken);
        if(series is null)
        {
            return ProblemResults.NotFound(SeriesCodes.NotFound, "Series", id);
        }
        List<ObservationBlock> instances = await db.ObservationBlocks.AsNoTracking().Where(o => o.SeriesId == id).ToListAsync(cancellationToken);
        return TypedResults.Ok(SeriesResponse.From(series, instances));
    }

    /// <summary>Returns the address of a series.</summary>
    /// <param name="id">Identifier of the series.</param>
    /// <returns>The address of a series.</returns>
    public static string PathOf(int id)
    {
        return FormattableString.Invariant($"/api/series/{id}");
    }

    /// <summary>Maps the endpoint.</summary>
    /// <param name="app">Builder to which the endpoints are added.</param>
    /// <returns>The same builder, so that calls can be chained.</returns>
    public static IEndpointRouteBuilder MapSeries(this IEndpointRouteBuilder app)
    {
        RouteHandlerBuilder endpoint = app.MapGet("/api/series/{id:int}", GetAsync);
        endpoint.WithTags("Series");
        endpoint.ProducesProblem(StatusCodes.Status404NotFound);
        return app;
    }
}