using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Paging;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Plans;

namespace NightPlanner.Api.Features.Plans.Versions;

internal static class PlanVersionsEndpoints
{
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
    public static ProblemHttpResult VersionNotFound(Guid planId, int number)
    {
        return ProblemResults.NotFound(PlanCodes.VersionNotFound, "Plan version", FormattableString.Invariant($"{planId}/{number}"));
    }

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