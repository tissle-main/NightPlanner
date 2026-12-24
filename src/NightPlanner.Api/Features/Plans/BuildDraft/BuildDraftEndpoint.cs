using System.Diagnostics;
using System.Globalization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Features.Sites;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Nights;
using NightPlanner.Domain.Plans;
using NightPlanner.Domain.Sites;
using NightPlanner.Planning;
using NightPlanner.Planning.Strategies;

namespace NightPlanner.Api.Features.Plans.BuildDraft;

internal static class BuildDraftEndpoint
{
    private static OrderOptimizationResponse? ToResponse(OrderOptimization? optimization)
    {
        if(optimization is null)
        {
            return null;
        }
        return new OrderOptimizationResponse(
            OverheadMinutesBefore: optimization.OverheadMinutesBefore,
            OverheadMinutesReordered: optimization.OverheadMinutesReordered,
            OverheadMinutesAfter: optimization.OverheadMinutesAfter,
            PlanValueBefore: decimal.Round(optimization.PlanValueBefore, 2),
            PlanValueAfter: decimal.Round(optimization.PlanValueAfter, 2)
        );
    }
    private static async Task<Results<Created<PlanResponse>, ProblemHttpResult>> BuildAsync(
        int siteId,
        DateOnly date,
        AppDbContext db,
        BuildDraftHandler handler,
        PlanReader reader,
        CancellationToken cancellationToken,
        string strategy = PlanningStrategies.Default,
        bool optimizeOrder = false
    )
    {
        if(!PlanningStrategies.Names.Contains(strategy))
        {
            return ProblemResults.Invalid(PlanCodes.StrategyUnknown, $"Strategy must be one of: {string.Join(", ", PlanningStrategies.Names)}.");
        }
        Site? site = await db.Sites.AsNoTracking().SingleOrDefaultAsync(s => s.Id == siteId, cancellationToken);
        if(site is null)
        {
            return ProblemResults.NotFound(SitesEndpoints.SiteNotFoundCode, "Site", siteId);
        }
        IQueryable<Night> requested = db.Nights.AsNoTracking().Where(n => n.SiteId == siteId && n.Date == date);
        Night? night = await requested.SingleOrDefaultAsync(cancellationToken);
        if(night is null)
        {
            return ProblemResults.NotFound(PlanCodes.NightNotFound, "Night", date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        }
        if(await db.NightPlans.AnyAsync(p => p.NightId == night.Id && p.Status == NightPlanStatus.Published, cancellationToken))
        {
            return ProblemResults.Conflict(
                code: PlanCodes.NightAlreadyPublished,
                detail: "The night already has a published plan, so a draft could not be published."
            );
        }
        BuiltDraft draft = await handler.HandleAsync(site, night, strategy, optimizeOrder, cancellationToken);
        PlanResponse? saved = await reader.ReadAsync(draft.PlanId, cancellationToken);
        PlanResponse stored = saved ?? throw new UnreachableException("The saved draft is missing.");
        PlanResponse plan = stored with
        {
            ElapsedMs = (long)draft.Elapsed.TotalMilliseconds,
            Optimization = ToResponse(draft.Optimization),
        };
        return TypedResults.Created($"/api/plans/{draft.PlanId}", plan);
    }

    public static IEndpointRouteBuilder MapBuildDraft(this IEndpointRouteBuilder app)
    {
        RouteHandlerBuilder endpoint = app.MapPost("/api/sites/{siteId:int}/nights/{date}/plans", BuildAsync);
        endpoint.WithTags("Plans");
        endpoint.ProducesProblem(StatusCodes.Status403Forbidden);
        endpoint.ProducesProblem(StatusCodes.Status404NotFound);
        endpoint.ProducesProblem(StatusCodes.Status409Conflict);
        endpoint.ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        endpoint.RequireAuthorization(policy =>
        {
            policy.RequireRole(Roles.Planner);
        });
        return app;
    }
}