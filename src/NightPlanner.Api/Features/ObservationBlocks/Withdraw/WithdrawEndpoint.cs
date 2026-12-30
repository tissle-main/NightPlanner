using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Security;

namespace NightPlanner.Api.Features.ObservationBlocks.Withdraw;

/// <summary>Endpoint that withdraws a block.</summary>
internal static class WithdrawEndpoint
{
    /// <summary>Checks the rights of the user and withdraws the block.</summary>
    /// <param name="id">Identifier of the observation block.</param>
    /// <param name="user">Authenticated user of the request.</param>
    /// <param name="owners">Finds out who owns the block.</param>
    /// <param name="handler">Handler that does the work.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Response 200 with the withdrawn and cancelled blocks, 403 when the user does not lead the program, or an error response.</returns>
    private static async Task<Results<Ok<WithdrawalResponse>, ForbidHttpResult, ProblemHttpResult>> WithdrawAsync(
        int id,
        ClaimsPrincipal user,
        BlockOwnerReader owners,
        WithdrawHandler handler,
        CancellationToken cancellationToken
    )
    {
        BlockOwner owner = await owners.FindAsync(id, user, cancellationToken);
        if(owner.ProgramId is not int programId)
        {
            return ProblemResults.NotFound(ObservationBlockCodes.NotFound, "Observation block", id);
        }
        if(!owner.IsCurrentUser)
        {
            return TypedResults.Forbid();
        }
        WithdrawalResponse response = await handler.HandleAsync(id, programId, user.RequireUserId(), cancellationToken);
        return TypedResults.Ok(response);
    }

    /// <summary>Maps the endpoint.</summary>
    /// <param name="app">Builder to which the endpoints are added.</param>
    /// <returns>The same builder, so that calls can be chained.</returns>
    public static IEndpointRouteBuilder MapWithdraw(this IEndpointRouteBuilder app)
    {
        RouteHandlerBuilder endpoint = app.MapPost("/api/observation-blocks/{id:int}/withdraw", WithdrawAsync);
        endpoint.WithTags("Observation blocks");
        endpoint.ProducesProblem(StatusCodes.Status403Forbidden);
        endpoint.ProducesProblem(StatusCodes.Status404NotFound);
        endpoint.ProducesProblem(StatusCodes.Status409Conflict);
        endpoint.RequireAuthorization(policy =>
        {
            policy.RequireRole(Roles.PrincipalInvestigator);
        });
        return app;
    }
}