using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Sites;

namespace NightPlanner.Api.Features.Telescopes;

internal static class TelescopesEndpoints
{
    public const string TelescopeNotFoundCode = "telescope_not_found";

    private static IQueryable<TelescopeResponse> Project(IQueryable<Telescope> telescopes)
    {
        return telescopes.Select(
            t => new TelescopeResponse(
                Id: t.Id,
                SiteId: t.SiteId,
                Name: t.Name,
                ChangeOverMinutes: t.ChangeOverMinutes,
                SlewRateDegPerMin: t.SlewRateDegPerMin,
                SettleMinutes: t.SettleMinutes,
                Ports: t.Ports
            )
        );
    }
    private static async Task<Ok<List<TelescopeResponse>>> GetTelescopesAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        IQueryable<Telescope> ordered = db.Telescopes.AsNoTracking().OrderBy(t => t.SiteId).ThenBy(t => t.Id);
        List<TelescopeResponse> telescopes = await Project(ordered).ToListAsync(cancellationToken);
        return TypedResults.Ok(telescopes);
    }
    private static async Task<Results<Ok<TelescopeResponse>, ProblemHttpResult>> GetTelescopeAsync(
        int id,
        AppDbContext db,
        CancellationToken cancellationToken
    )
    {
        TelescopeResponse? telescope = await Project(db.Telescopes.AsNoTracking().Where(t => t.Id == id)).SingleOrDefaultAsync(cancellationToken);
        return telescope is null ? ProblemResults.NotFound(TelescopeNotFoundCode, "Telescope", id) : TypedResults.Ok(telescope);
    }

    public static IEndpointRouteBuilder MapTelescopesEndpoints(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder group = app.MapGroup("/api/telescopes").WithTags("Telescopes");
        group.MapGet("/", GetTelescopesAsync);
        RouteHandlerBuilder single = group.MapGet("/{id:int}", GetTelescopeAsync);
        single.ProducesProblem(StatusCodes.Status404NotFound);
        return app;
    }
}