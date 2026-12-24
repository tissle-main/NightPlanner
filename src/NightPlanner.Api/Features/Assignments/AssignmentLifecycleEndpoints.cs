using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Security;

namespace NightPlanner.Api.Features.Assignments;

internal static class AssignmentLifecycleEndpoints
{
    private static Results<Ok<AssignmentResponse>, ProblemHttpResult> ToResult(AssignmentResponse? changed, int id)
    {
        return changed is null ? ProblemResults.NotFound(AssignmentCodes.NotFound, "Assignment", id) : TypedResults.Ok(changed);
    }
    private static async Task<Results<Ok<AssignmentResponse>, ProblemHttpResult>> StartAsync(
        int id,
        AssignmentLifecycleHandler handler,
        CancellationToken cancellationToken
    )
    {
        return ToResult(await handler.StartAsync(id, cancellationToken), id);
    }
    private static async Task<Results<Ok<AssignmentResponse>, ProblemHttpResult>> CompleteAsync(
        int id,
        AssignmentLifecycleHandler handler,
        CancellationToken cancellationToken
    )
    {
        return ToResult(await handler.CompleteAsync(id, cancellationToken), id);
    }
    private static async Task<Results<Ok<AssignmentResponse>, ProblemHttpResult>> FailAsync(
        int id,
        ClaimsPrincipal user,
        AssignmentLifecycleHandler handler,
        CancellationToken cancellationToken
    )
    {
        return ToResult(await handler.FailAsync(id, user.RequireUserId(), cancellationToken), id);
    }

    public static IEndpointRouteBuilder MapAssignmentLifecycle(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder group = app.MapGroup("/api/assignments/{id:int}");
        group.WithTags("Assignments");
        group.ProducesProblem(StatusCodes.Status403Forbidden);
        group.ProducesProblem(StatusCodes.Status404NotFound);
        group.ProducesProblem(StatusCodes.Status409Conflict);
        group.RequireAuthorization(policy =>
        {
            policy.RequireRole(Roles.Operator);
        });
        group.MapPost("/start", StartAsync);
        group.MapPost("/complete", CompleteAsync);
        group.MapPost("/fail", FailAsync);
        return app;
    }
}