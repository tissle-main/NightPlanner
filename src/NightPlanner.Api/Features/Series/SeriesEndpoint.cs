using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Series;

namespace NightPlanner.Api.Features.Series;

internal static class SeriesEndpoint
{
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
    public static string PathOf(int id)
    {
        return FormattableString.Invariant($"/api/series/{id}");
    }

    public static IEndpointRouteBuilder MapSeries(this IEndpointRouteBuilder app)
    {
        RouteHandlerBuilder endpoint = app.MapGet("/api/series/{id:int}", GetAsync);
        endpoint.WithTags("Series");
        endpoint.ProducesProblem(StatusCodes.Status404NotFound);
        return app;
    }
}