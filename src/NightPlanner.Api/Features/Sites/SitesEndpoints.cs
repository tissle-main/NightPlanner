using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Persistence;

namespace NightPlanner.Api.Features.Sites;

/// <summary>Endpoints for reading sites.</summary>
internal static class SitesEndpoints
{
    /// <summary>The site does not exist.</summary>
    public const string SiteNotFoundCode = "site_not_found";

    /// <summary>Returns all the sites.</summary>
    /// <param name="db">Database of the application.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Response 200 with the sites.</returns>
    private static async Task<Ok<List<SiteResponse>>> GetSitesAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        IQueryable<SiteResponse> query = db.Sites.AsNoTracking().OrderBy(s => s.Name).ThenBy(s => s.Id).Select(
            s => new SiteResponse(s.Id, s.Name, s.TimeZoneId)
        );
        List<SiteResponse> sites = await query.ToListAsync(cancellationToken);
        return TypedResults.Ok(sites);
    }

    /// <summary>Returns one site.</summary>
    /// <param name="id">Identifier of the site.</param>
    /// <param name="db">Database of the application.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Response 200 with the site, or an error response.</returns>
    private static async Task<Results<Ok<SiteResponse>, ProblemHttpResult>> GetSiteAsync(int id, AppDbContext db, CancellationToken cancellationToken)
    {
        IQueryable<SiteResponse> query = db.Sites.AsNoTracking().Where(s => s.Id == id).Select(
            s => new SiteResponse(s.Id, s.Name, s.TimeZoneId)
        );
        SiteResponse? site = await query.SingleOrDefaultAsync(cancellationToken);
        return site is null ? ProblemResults.NotFound(SiteNotFoundCode, "Site", id) : TypedResults.Ok(site);
    }

    /// <summary>Maps the endpoints of this class.</summary>
    /// <param name="app">Builder to which the endpoints are added.</param>
    /// <returns>The same builder, so that calls can be chained.</returns>
    public static IEndpointRouteBuilder MapSitesEndpoints(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder group = app.MapGroup("/api/sites").WithTags("Sites");
        group.MapGet("/", GetSitesAsync);
        RouteHandlerBuilder single = group.MapGet("/{id:int}", GetSiteAsync);
        single.ProducesProblem(StatusCodes.Status404NotFound);
        return app;
    }
}