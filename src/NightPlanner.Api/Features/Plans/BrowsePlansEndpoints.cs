using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Paging;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.Persistence;

namespace NightPlanner.Api.Features.Plans;

/// <summary>Endpoints with which planners read any plan, drafts included.</summary>
internal static class BrowsePlansEndpoints
{
    /// <summary>Returns one plan.</summary>
    /// <param name="planId">Identifier of the plan.</param>
    /// <param name="reader">Reader of the data.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Response 200 with the plan, or an error response.</returns>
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

    /// <summary>Returns a page of the blocks that did not get into the plan.</summary>
    /// <param name="planId">Identifier of the plan.</param>
    /// <param name="db">Database of the application.</param>
    /// <param name="reader">Reader of the data.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <param name="reason">Code of the reason to filter by; null for all of them.</param>
    /// <param name="page">Page number, starting from one.</param>
    /// <param name="pageSize">Number of items on a page.</param>
    /// <returns>Response 200 with the page, or an error response.</returns>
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

    /// <summary>Maps the endpoints of this class.</summary>
    /// <param name="app">Builder to which the endpoints are added.</param>
    /// <returns>The same builder, so that calls can be chained.</returns>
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