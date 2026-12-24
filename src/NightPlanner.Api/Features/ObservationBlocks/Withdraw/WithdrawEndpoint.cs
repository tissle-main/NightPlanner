using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Security;

namespace NightPlanner.Api.Features.ObservationBlocks.Withdraw;

internal static class WithdrawEndpoint
{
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