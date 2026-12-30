using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Features.Telescopes;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Sites;

namespace NightPlanner.Api.Features.MaintenanceWindows;

/// <summary>Endpoint for reading the maintenance windows of a telescope.</summary>
internal static class BrowseMaintenanceWindowsEndpoint
{
    /// <summary>Returns the maintenance windows of the telescope.</summary>
    /// <param name="telescopeId">Identifier of the telescope.</param>
    /// <param name="db">Database of the application.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Response 200 with the maintenance windows, or an error response.</returns>
    private static async Task<Results<Ok<List<MaintenanceWindowResponse>>, ProblemHttpResult>> GetAsync(
        int telescopeId,
        AppDbContext db,
        CancellationToken cancellationToken
    )
    {
        if(!await db.Telescopes.AnyAsync(t => t.Id == telescopeId, cancellationToken))
        {
            return ProblemResults.NotFound(TelescopesEndpoints.TelescopeNotFoundCode, "Telescope", telescopeId);
        }
        IQueryable<MaintenanceWindow> windows = db.MaintenanceWindows.Where(w => w.TelescopeId == telescopeId);
        IQueryable<MaintenanceWindowResponse> responses = windows.OrderBy(w => w.Start).ThenBy(w => w.Id).Select(
            w => new MaintenanceWindowResponse(w.Id, w.TelescopeId, w.Start, w.End)
        );
        return TypedResults.Ok(await responses.ToListAsync(cancellationToken));
    }

    /// <summary>Returns the address of the windows of a telescope.</summary>
    /// <param name="telescopeId">Identifier of the telescope.</param>
    /// <returns>The address of the windows of a telescope.</returns>
    public static string PathOf(int telescopeId)
    {
        return FormattableString.Invariant($"/api/telescopes/{telescopeId}/maintenance-windows");
    }

    /// <summary>Maps the endpoint.</summary>
    /// <param name="app">Builder to which the endpoints are added.</param>
    /// <returns>The same builder, so that calls can be chained.</returns>
    public static IEndpointRouteBuilder MapBrowseMaintenanceWindows(this IEndpointRouteBuilder app)
    {
        RouteHandlerBuilder endpoint = app.MapGet("/api/telescopes/{telescopeId:int}/maintenance-windows", GetAsync);
        endpoint.WithTags("Maintenance windows");
        endpoint.ProducesProblem(StatusCodes.Status404NotFound);
        return app;
    }
}