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
using NightPlanner.Planning.Strategies;

namespace NightPlanner.Api.Features.Plans.BuildDraft;

/// <summary>Endpoint that builds a draft for a night of a site.</summary>
internal static class BuildDraftEndpoint
{
    /// <summary>Checks the parameters, builds the draft and returns it.</summary>
    /// <param name="siteId">Identifier of the site.</param>
    /// <param name="date">Date of the night.</param>
    /// <param name="db">Database of the application.</param>
    /// <param name="handler">Handler that does the work.</param>
    /// <param name="reader">Reader of the data.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <param name="strategy">Name of the planning strategy.</param>
    /// <param name="optimizeOrder">Whether to reduce the overhead by changing the order of observations.</param>
    /// <returns>Response 201 with the plan, or an error response.</returns>
    /// <exception cref="UnreachableException">The draft that has just been saved cannot be read.</exception>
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
            Optimization = OrderOptimizationResponse.From(draft.Optimization),
        };
        return TypedResults.Created($"/api/plans/{draft.PlanId}", plan);
    }

    /// <summary>Maps the endpoint.</summary>
    /// <param name="app">Builder to which the endpoints are added.</param>
    /// <returns>The same builder, so that calls can be chained.</returns>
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