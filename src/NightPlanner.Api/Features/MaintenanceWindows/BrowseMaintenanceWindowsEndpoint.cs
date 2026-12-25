using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Features.Telescopes;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Sites;

namespace NightPlanner.Api.Features.MaintenanceWindows;

internal static class BrowseMaintenanceWindowsEndpoint
{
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
    public static string PathOf(int telescopeId)
    {
        return FormattableString.Invariant($"/api/telescopes/{telescopeId}/maintenance-windows");
    }

    public static IEndpointRouteBuilder MapBrowseMaintenanceWindows(this IEndpointRouteBuilder app)
    {
        RouteHandlerBuilder endpoint = app.MapGet("/api/telescopes/{telescopeId:int}/maintenance-windows", GetAsync);
        endpoint.WithTags("Maintenance windows");
        endpoint.ProducesProblem(StatusCodes.Status404NotFound);
        return app;
    }
}