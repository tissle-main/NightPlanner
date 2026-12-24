using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Features.Plans.Versions;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Plans;

namespace NightPlanner.Api.Features.Plans.Rollback;

internal static class RollbackEndpoint
{
    private static async Task<Results<Ok<PlanResponse>, ProblemHttpResult>> RollBackAsync(
        Guid planId,
        int number,
        ClaimsPrincipal user,
        AppDbContext db,
        RollbackHandler handler,
        CancellationToken cancellationToken
    )
    {
        //Before the transaction and its locks: a version never changes.
        IQueryable<PlanVersion> named = db.PlanVersions.AsNoTracking().Where(v => v.PlanId == planId && v.Number == number);
        if(await named.SingleOrDefaultAsync(cancellationToken) is not PlanVersion version)
        {
            return PlanVersionsEndpoints.VersionNotFound(planId, number);
        }
        PlanChangeOutcome outcome = await handler.HandleAsync(version, user.RequireUserId(), cancellationToken);
        return outcome.ToResult(planId);
    }

    public static IEndpointRouteBuilder MapRollback(this IEndpointRouteBuilder app)
    {
        RouteHandlerBuilder endpoint = app.MapPost("/api/plans/{planId:guid}/versions/{number:int}/rollback", RollBackAsync);
        endpoint.WithTags("Plan versions");
        endpoint.ProducesProblem(StatusCodes.Status403Forbidden);
        endpoint.ProducesProblem(StatusCodes.Status404NotFound);
        endpoint.ProducesProblem(StatusCodes.Status409Conflict);
        endpoint.RequireAuthorization(policy =>
        {
            policy.RequireRole(Roles.Planner);
        });
        return app;
    }
}