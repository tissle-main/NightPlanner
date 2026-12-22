using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Persistence;

namespace NightPlanner.Api.Features.Sites;

internal static class SitesEndpoints
{
    public const string SiteNotFoundCode = "site_not_found";

    private static async Task<Ok<List<SiteResponse>>> GetSitesAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        IQueryable<SiteResponse> query = db.Sites.AsNoTracking().OrderBy(s => s.Name).ThenBy(s => s.Id).Select(
            s => new SiteResponse(s.Id, s.Name, s.TimeZoneId)
        );
        List<SiteResponse> sites = await query.ToListAsync(cancellationToken);
        return TypedResults.Ok(sites);
    }
    private static async Task<Results<Ok<SiteResponse>, ProblemHttpResult>> GetSiteAsync(int id, AppDbContext db, CancellationToken cancellationToken)
    {
        IQueryable<SiteResponse> query = db.Sites.AsNoTracking().Where(s => s.Id == id).Select(
            s => new SiteResponse(s.Id, s.Name, s.TimeZoneId)
        );
        SiteResponse? site = await query.SingleOrDefaultAsync(cancellationToken);
        return site is null ? ProblemResults.NotFound(SiteNotFoundCode, "Site", id) : TypedResults.Ok(site);
    }

    public static IEndpointRouteBuilder MapSitesEndpoints(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder group = app.MapGroup("/api/sites").WithTags("Sites");
        group.MapGet("/", GetSitesAsync);
        RouteHandlerBuilder single = group.MapGet("/{id:int}", GetSiteAsync);
        single.ProducesProblem(StatusCodes.Status404NotFound);
        return app;
    }
}