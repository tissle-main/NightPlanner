using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Paging;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.Persistence;

namespace NightPlanner.Api.Features.Plans;

internal static class BrowsePlansEndpoints
{
    private static async Task<Results<Ok<PlanResponse>, ProblemHttpResult>> GetPlanAsync(
        Guid planId,
        PlanReader reader,
        CancellationToken cancellationToken
    )
    {
        PlanResponse? plan = await reader.ReadAsync(planId, cancellationToken);
        if(plan is null)
        {
            return ProblemResults.NotFound(PlanCodes.NotFound, "Plan", planId.ToString());
        }
        return TypedResults.Ok(plan);
    }
    private static async Task<Results<Ok<PageResponse<UnscheduledBlockResponse>>, ProblemHttpResult>> GetUnscheduledAsync(
        Guid planId,
        AppDbContext db,
        PlanReader reader,
        CancellationToken cancellationToken,
        string? reason = null,
        int page = 1,
        int pageSize = PageRequest.DefaultPageSize
    )
    {
        if(!PageRequest.IsValid(page, pageSize))
        {
            return PageRequest.Invalid();
        }
        if(!await db.NightPlans.AnyAsync(p => p.Id == planId, cancellationToken))
        {
            return ProblemResults.NotFound(PlanCodes.NotFound, "Plan", planId.ToString());
        }
        return TypedResults.Ok(await reader.ReadUnscheduledPageAsync(planId, reason, page, pageSize, cancellationToken));
    }

    public static IEndpointRouteBuilder MapBrowsePlans(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder group = app.MapGroup("/api/plans/{planId:guid}").WithTags("Plans");
        group.RequireAuthorization(policy =>
        {
            policy.RequireRole(Roles.Planner);
        });
        group.ProducesProblem(StatusCodes.Status403Forbidden);
        group.ProducesProblem(StatusCodes.Status404NotFound);
        group.MapGet("/", GetPlanAsync);
        RouteHandlerBuilder unscheduled = group.MapGet("/unscheduled", GetUnscheduledAsync);
        unscheduled.ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        return app;
    }
}