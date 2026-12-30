using System.Diagnostics;
using System.Globalization;
using Microsoft.AspNetCore.Http.HttpResults;
using NightPlanner.Api.Features.Plans.BuildDraft;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Planning.Strategies;

namespace NightPlanner.Api.Features.Plans.BuildNightDrafts;

/// <summary>Endpoint that builds drafts for all the sites on one night.</summary>
internal static class BuildNightDraftsEndpoint
{
    /// <summary>Returns the error for a night that cannot be planned at any site.</summary>
    /// <param name="date">Date of the night.</param>
    /// <param name="skipped">Skipped sites with the reasons.</param>
    /// <returns>The error response.</returns>
    private static ProblemHttpResult NothingToPlan(DateOnly date, IReadOnlyList<SkippedSiteResponse> skipped)
    {
        if(skipped.All(s => s.Code == PlanCodes.NightNotFound))
        {
            return ProblemResults.NotFound(PlanCodes.NightNotFound, "Night", date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        }
        return ProblemResults.Conflict(PlanCodes.NoOpenNights, "The night has ended or already has a published plan at every site.");
    }

    /// <summary>Checks the parameters, builds the drafts and returns them.</summary>
    /// <param name="date">Date of the night.</param>
    /// <param name="handler">Handler that does the work.</param>
    /// <param name="reader">Reader of the data.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <param name="strategy">Name of the planning strategy.</param>
    /// <param name="optimizeOrder">Whether to reduce the overhead by changing the order of observations.</param>
    /// <returns>Response 200 with the drafts, or an error response.</returns>
    /// <exception cref="UnreachableException">A draft that has just been saved cannot be read.</exception>
    private static async Task<Results<Ok<NightDraftsResponse>, ProblemHttpResult>> BuildAsync(
        DateOnly date,
        BuildNightDraftsHandler handler,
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
        NightDraftsOutcome outcome = await handler.HandleAsync(date, strategy, optimizeOrder, cancellationToken);
        if(outcome.Drafts.Count == 0)
        {
            return NothingToPlan(date, outcome.Skipped);
        }
        List<PlanResponse> plans = [];
        foreach(BuiltSiteDraft draft in outcome.Drafts)
        {
            PlanResponse? saved = await reader.ReadAsync(draft.PlanId, cancellationToken);
            PlanResponse stored = saved ?? throw new UnreachableException("The saved draft is missing.");
            plans.Add(stored with
            {
                Optimization = OrderOptimizationResponse.From(draft.Optimization),
            });
        }
        return TypedResults.Ok(new NightDraftsResponse(
            Night: date,
            Strategy: strategy,
            PlanValue: decimal.Round(outcome.Drafts.Sum(d => d.PlanValue), 2),
            ElapsedMs: (long)outcome.Elapsed.TotalMilliseconds,
            Plans: plans,
            Skipped: outcome.Skipped
        ));
    }

    /// <summary>Maps the endpoint.</summary>
    /// <param name="app">Builder to which the endpoints are added.</param>
    /// <returns>The same builder, so that calls can be chained.</returns>
    public static IEndpointRouteBuilder MapBuildNightDrafts(this IEndpointRouteBuilder app)
    {
        RouteHandlerBuilder endpoint = app.MapPost("/api/nights/{date}/plans", BuildAsync);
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