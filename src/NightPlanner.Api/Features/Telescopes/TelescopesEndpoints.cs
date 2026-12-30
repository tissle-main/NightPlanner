using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Sites;

namespace NightPlanner.Api.Features.Telescopes;

/// <summary>Endpoints for reading telescopes.</summary>
internal static class TelescopesEndpoints
{
    /// <summary>The telescope does not exist.</summary>
    public const string TelescopeNotFoundCode = "telescope_not_found";

    /// <summary>Selects the fields of the response in the database query.</summary>
    /// <param name="telescopes">Telescopes to select from.</param>
    /// <returns>Query of the responses.</returns>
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

    /// <summary>Returns all the telescopes.</summary>
    /// <param name="db">Database of the application.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Response 200 with the telescopes.</returns>
    private static async Task<Ok<List<TelescopeResponse>>> GetTelescopesAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        IQueryable<Telescope> ordered = db.Telescopes.AsNoTracking().OrderBy(t => t.SiteId).ThenBy(t => t.Id);
        List<TelescopeResponse> telescopes = await Project(ordered).ToListAsync(cancellationToken);
        return TypedResults.Ok(telescopes);
    }

    /// <summary>Returns one telescope.</summary>
    /// <param name="id">Identifier of the telescope.</param>
    /// <param name="db">Database of the application.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Response 200 with the telescope, or an error response.</returns>
    private static async Task<Results<Ok<TelescopeResponse>, ProblemHttpResult>> GetTelescopeAsync(
        int id,
        AppDbContext db,
        CancellationToken cancellationToken
    )
    {
        TelescopeResponse? telescope = await Project(db.Telescopes.AsNoTracking().Where(t => t.Id == id)).SingleOrDefaultAsync(cancellationToken);
        return telescope is null ? ProblemResults.NotFound(TelescopeNotFoundCode, "Telescope", id) : TypedResults.Ok(telescope);
    }

    /// <summary>Maps the endpoints of this class.</summary>
    /// <param name="app">Builder to which the endpoints are added.</param>
    /// <returns>The same builder, so that calls can be chained.</returns>
    public static IEndpointRouteBuilder MapTelescopesEndpoints(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder group = app.MapGroup("/api/telescopes").WithTags("Telescopes");
        group.MapGet("/", GetTelescopesAsync);
        RouteHandlerBuilder single = group.MapGet("/{id:int}", GetTelescopeAsync);
        single.ProducesProblem(StatusCodes.Status404NotFound);
        return app;
    }
}