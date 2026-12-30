using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Security;

namespace NightPlanner.Api.Features.Assignments;

/// <summary>Endpoints with which an operator reports the progress of observations.</summary>
internal static class AssignmentLifecycleEndpoints
{
    /// <summary>Returns the changed assignment, or 404 when there is none.</summary>
    /// <param name="changed">Changed assignment; null when it does not exist.</param>
    /// <param name="id">Identifier of the assignment.</param>
    /// <returns>Response 200 with the changed assignment, or an error response.</returns>
    private static Results<Ok<AssignmentResponse>, ProblemHttpResult> ToResult(AssignmentResponse? changed, int id)
    {
        return changed is null ? ProblemResults.NotFound(AssignmentCodes.NotFound, "Assignment", id) : TypedResults.Ok(changed);
    }

    /// <summary>Records the start of an observation.</summary>
    /// <param name="id">Identifier of the assignment.</param>
    /// <param name="handler">Handler that does the work.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Response 200 with the changed assignment, or an error response.</returns>
    private static async Task<Results<Ok<AssignmentResponse>, ProblemHttpResult>> StartAsync(
        int id,
        AssignmentLifecycleHandler handler,
        CancellationToken cancellationToken
    )
    {
        return ToResult(await handler.StartAsync(id, cancellationToken), id);
    }

    /// <summary>Records the successful end of an observation.</summary>
    /// <param name="id">Identifier of the assignment.</param>
    /// <param name="handler">Handler that does the work.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Response 200 with the changed assignment, or an error response.</returns>
    private static async Task<Results<Ok<AssignmentResponse>, ProblemHttpResult>> CompleteAsync(
        int id,
        AssignmentLifecycleHandler handler,
        CancellationToken cancellationToken
    )
    {
        return ToResult(await handler.CompleteAsync(id, cancellationToken), id);
    }

    /// <summary>Records a failed observation.</summary>
    /// <param name="id">Identifier of the assignment.</param>
    /// <param name="user">Authenticated user of the request.</param>
    /// <param name="handler">Handler that does the work.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Response 200 with the changed assignment, or an error response.</returns>
    private static async Task<Results<Ok<AssignmentResponse>, ProblemHttpResult>> FailAsync(
        int id,
        ClaimsPrincipal user,
        AssignmentLifecycleHandler handler,
        CancellationToken cancellationToken
    )
    {
        return ToResult(await handler.FailAsync(id, user.RequireUserId(), cancellationToken), id);
    }

    /// <summary>Maps the endpoints of this class.</summary>
    /// <param name="app">Builder to which the endpoints are added.</param>
    /// <returns>The same builder, so that calls can be chained.</returns>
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