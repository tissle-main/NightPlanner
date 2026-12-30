using System.Globalization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Features.Sites;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Plans;

namespace NightPlanner.Api.Features.Plans;

/// <summary>Endpoint for reading the published plan of a night.</summary>
internal static class PublishedPlanEndpoint
{
    /// <summary>Returns the published plan of the night.</summary>
    /// <param name="siteId">Identifier of the site.</param>
    /// <param name="date">Date of the night.</param>
    /// <param name="db">Database of the application.</param>
    /// <param name="reader">Reader of the data.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Response 200 with the plan, or an error response.</returns>
    private static async Task<Results<Ok<PlanResponse>, ProblemHttpResult>> GetAsync(
        int siteId,
        DateOnly date,
        AppDbContext db,
        PlanReader reader,
        CancellationToken cancellationToken
    )
    {
        if(!await db.Sites.AnyAsync(s => s.Id == siteId, cancellationToken))
        {
            return ProblemResults.NotFound(SitesEndpoints.SiteNotFoundCode, "Site", siteId);
        }
        string night = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        IQueryable<int?> nightIds = db.Nights.Where(n => n.SiteId == siteId && n.Date == date).Select(n => (int?)n.Id);
        int? nightId = await nightIds.SingleOrDefaultAsync(cancellationToken);
        if(nightId is null)
        {
            return ProblemResults.NotFound(PlanCodes.NightNotFound, "Night", night);
        }

        //A closed plan was published too. Other roles never see drafts.
        IQueryable<NightPlan> published = db.NightPlans.Where(p => p.NightId == nightId && p.Status != NightPlanStatus.Draft);
        Guid? planId = await published.OrderByDescending(p => p.PublishedAt).Select(p => (Guid?)p.Id).FirstOrDefaultAsync(cancellationToken);
        PlanResponse? plan = planId is null ? null : await reader.ReadAsync(planId.Value, cancellationToken);
        if(plan is null)
        {
            return ProblemResults.NotFound(PlanCodes.NotPublished, "Published plan for night", night);
        }
        return TypedResults.Ok(plan);
    }

    /// <summary>Maps the endpoint.</summary>
    /// <param name="app">Builder to which the endpoints are added.</param>
    /// <returns>The same builder, so that calls can be chained.</returns>
    public static IEndpointRouteBuilder MapPublishedPlan(this IEndpointRouteBuilder app)
    {
        RouteHandlerBuilder endpoint = app.MapGet("/api/sites/{siteId:int}/nights/{date}/plan", GetAsync);
        endpoint.WithTags("Plans");
        endpoint.ProducesProblem(StatusCodes.Status404NotFound);
        return app;
    }
}