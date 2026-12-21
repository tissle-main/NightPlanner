using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Persistence;

namespace NightPlanner.Api.Features.Sites;

internal static class SitesEndpoints
{
    public const string SiteNotFoundCode = "site_not_found";

    private static async Task<Ok<List<SiteResponse>>> GetSitesAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        IQueryable<SiteResponse> query = db.Sites.AsNoTracking().OrderBy(static s => s.Name).ThenBy(static s => s.Id).Select(
            static s => new SiteResponse(s.Id, s.Name, s.TimeZoneId)
        );
        List<SiteResponse> sites = await query.ToListAsync(cancellationToken);
        return TypedResults.Ok(sites);
    }
    private static async Task<Results<Ok<SiteResponse>, ProblemHttpResult>> GetSiteAsync(int id, AppDbContext db, CancellationToken cancellationToken)
    {
        IQueryable<SiteResponse> query = db.Sites.AsNoTracking().Where(s => s.Id == id).Select(
            static s => new SiteResponse(s.Id, s.Name, s.TimeZoneId)
        );
        SiteResponse? site = await query.SingleOrDefaultAsync(cancellationToken);
        if(site is null)
        {
            Dictionary<string, object?> extensions = new()
            {
                ["code"] = SiteNotFoundCode,
            };
            return TypedResults.Problem(
                detail: $"Site {id} was not found.",
                statusCode: StatusCodes.Status404NotFound,
                title: "Site not found",
                extensions: extensions
            );
        }
        return TypedResults.Ok(site);
    }

    public static IEndpointRouteBuilder MapSitesEndpoints(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder group = app.MapGroup("/api/sites").WithTags("Sites");
        group.MapGet("/", GetSitesAsync);
        group.MapGet("/{id:int}", GetSiteAsync);
        return app;
    }
}