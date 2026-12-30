using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Paging;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Plans;

namespace NightPlanner.Api.Features.Plans.Versions;

/// <summary>Endpoints for reading the history of a plan.</summary>
internal static class PlanVersionsEndpoints
{
    /// <summary>Loads two versions of a plan by number.</summary>
    /// <param name="db">Database of the application.</param>
    /// <param name="planId">Identifier of the plan.</param>
    /// <param name="first">Number of the first version.</param>
    /// <param name="second">Number of the second version.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>The versions that exist, by number.</returns>
    private static async Task<Dictionary<int, PlanVersion>> LoadAsync(
        AppDbContext db,
        Guid planId,
        int first,
        int second,
        CancellationToken cancellationToken
    )
    {
        IQueryable<PlanVersion> versions = db.PlanVersions.AsNoTracking().Where(
            v => v.PlanId == planId && (v.Number == first || v.Number == second)
        );
        return await versions.ToDictionaryAsync(v => v.Number, cancellationToken);
    }

    /// <summary>Returns a page of the versions.</summary>
    /// <param name="planId">Identifier of the plan.</param>
    /// <param name="db">Database of the application.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <param name="page">Page number, starting from one.</param>
    /// <param name="pageSize">Number of items on a page.</param>
    /// <returns>Response 200 with the page, or an error response.</returns>
    private static async Task<Results<Ok<PageResponse<PlanVersionResponse>>, ProblemHttpResult>> ListAsync(
        Guid planId,
        AppDbContext db,
        CancellationToken cancellationToken,
        int page = 1,
        int pageSize = PageRequest.DefaultPageSize
    )
    {
        if(!PageRequest.IsValid(page, pageSize))
        {
            return PageRequest.Invalid();
        }

        //A draft has no versions, and only planners may know that it exists.
        IQueryable<PlanVersion> versions = db.PlanVersions.AsNoTracking().Where(v => v.PlanId == planId);
        int total = await versions.CountAsync(cancellationToken);
        if(total == 0)
        {
            return ProblemResults.NotFound(PlanCodes.NotFound, "Plan", planId.ToString());
        }

        //One more than the page: the changes of the oldest version of the page are the difference from the version before it.
        IQueryable<PlanVersion> newest = versions.OrderByDescending(v => v.Number).Skip((page - 1) * pageSize).Take(pageSize + 1);
        List<PlanVersion> loaded = await newest.ToListAsync(cancellationToken);
        List<PlanVersionResponse> items = loaded.Take(pageSize).Select(
            selector: PlanVersionResponse(PlanVersion version, int index) =>
            {
                return PlanVersionResponse.From(version, loaded.ElementAtOrDefault(index + 1));
            }
        ).ToList();
        return TypedResults.Ok(new PageResponse<PlanVersionResponse>(items, page, pageSize, total));
    }

    /// <summary>Returns one version with its assignments.</summary>
    /// <param name="planId">Identifier of the plan.</param>
    /// <param name="number">Number of the version.</param>
    /// <param name="db">Database of the application.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Response 200 with the version, or an error response.</returns>
    private static async Task<Results<Ok<PlanVersionDetailsResponse>, ProblemHttpResult>> GetAsync(
        Guid planId,
        int number,
        AppDbContext db,
        CancellationToken cancellationToken
    )
    {
        Dictionary<int, PlanVersion> versions = await LoadAsync(db, planId, number, number - 1, cancellationToken);
        if(!versions.TryGetValue(number, out PlanVersion? version))
        {
            return VersionNotFound(planId, number);
        }
        IEnumerable<VersionAssignmentResponse> assignments = version.Assignments.Select(VersionAssignmentResponse.From);
        return TypedResults.Ok(new PlanVersionDetailsResponse(
            Version: PlanVersionResponse.From(version, versions.GetValueOrDefault(number - 1)),
            Assignments: assignments.OrderBy(a => a.Start).ThenBy(a => a.TelescopeId).ThenBy(a => a.ObId).ToList()
        ));
    }

    /// <summary>Compares any two versions.</summary>
    /// <param name="planId">Identifier of the plan.</param>
    /// <param name="from">Number of the version to compare from.</param>
    /// <param name="to">Number of the version to compare to.</param>
    /// <param name="db">Database of the application.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Response 200 with the difference, or an error response.</returns>
    private static async Task<Results<Ok<PlanDiffResponse>, ProblemHttpResult>> DiffAsync(
        Guid planId,
        int from,
        int to,
        AppDbContext db,
        CancellationToken cancellationToken
    )
    {
        Dictionary<int, PlanVersion> versions = await LoadAsync(db, planId, from, to, cancellationToken);
        if(!versions.TryGetValue(from, out PlanVersion? left))
        {
            return VersionNotFound(planId, from);
        }
        if(!versions.TryGetValue(to, out PlanVersion? right))
        {
            return VersionNotFound(planId, to);
        }
        return TypedResults.Ok(PlanDiffResponse.Between(left, right));
    }

    /// <summary>Returns 404 for an unknown version.</summary>
    /// <param name="planId">Identifier of the plan.</param>
    /// <param name="number">Number of the version.</param>
    /// <returns>The error response.</returns>
    public static ProblemHttpResult VersionNotFound(Guid planId, int number)
    {
        return ProblemResults.NotFound(PlanCodes.VersionNotFound, "Plan version", FormattableString.Invariant($"{planId}/{number}"));
    }

    /// <summary>Maps the endpoints of this class.</summary>
    /// <param name="app">Builder to which the endpoints are added.</param>
    /// <returns>The same builder, so that calls can be chained.</returns>
    public static IEndpointRouteBuilder MapPlanVersions(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder group = app.MapGroup("/api/plans/{planId:guid}/versions").WithTags("Plan versions");
        group.ProducesProblem(StatusCodes.Status404NotFound);
        RouteHandlerBuilder list = group.MapGet("/", ListAsync);
        list.ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        group.MapGet("/{number:int}", GetAsync);
        group.MapGet("/{from:int}/diff/{to:int}", DiffAsync);
        return app;
    }
}