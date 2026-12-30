using System.Security.Claims;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.ObservationBlocks;

namespace NightPlanner.Api.Features.ObservationBlocks.ChangeDependencies;

/// <summary>Endpoint that replaces the dependencies of a block.</summary>
internal static class ChangeDependenciesEndpoint
{
    /// <summary>Checks the rights of the user and the request and replaces the dependencies.</summary>
    /// <param name="id">Identifier of the observation block.</param>
    /// <param name="request">Body of the request.</param>
    /// <param name="user">Authenticated user of the request.</param>
    /// <param name="db">Database of the application.</param>
    /// <param name="owners">Finds out who owns the block.</param>
    /// <param name="validator">Validator of the request.</param>
    /// <param name="handler">Handler that does the work.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Response 200 with the observation block, 403 when the user does not lead the program, or an error response.</returns>
    private static async Task<Results<Ok<ObservationBlockResponse>, ForbidHttpResult, ProblemHttpResult>> ChangeAsync(
        int id,
        ChangeDependenciesRequest request,
        ClaimsPrincipal user,
        AppDbContext db,
        BlockOwnerReader owners,
        IValidator<ChangeDependenciesRequest> validator,
        ChangeDependenciesHandler handler,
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
        ValidationResult validation = validator.Validate(request);
        if(!validation.IsValid)
        {
            return ProblemResults.ValidationFailed(RequestErrors.From(validation));
        }
        DependencyChangeOutcome outcome = await handler.HandleAsync(
            blockId: id,
            programId: programId,
            requested: request.Dependencies!,
            userId: user.RequireUserId(),
            cancellationToken: cancellationToken
        );
        if(outcome.Errors.Count > 0)
        {
            return ProblemResults.ValidationFailed(outcome.Errors);
        }
        if(outcome.Cycle is not null)
        {
            return ProblemResults.DependencyCycle(outcome.Cycle);
        }
        IQueryable<ObservationBlock> changed = db.ObservationBlocks.AsNoTracking().Where(o => o.Id == id);
        ObservationBlockResponse response = await changed.ToResponses().SingleAsync(cancellationToken);
        return TypedResults.Ok(response);
    }

    /// <summary>Maps the endpoint.</summary>
    /// <param name="app">Builder to which the endpoints are added.</param>
    /// <returns>The same builder, so that calls can be chained.</returns>
    public static IEndpointRouteBuilder MapChangeDependencies(this IEndpointRouteBuilder app)
    {
        RouteHandlerBuilder endpoint = app.MapPut("/api/observation-blocks/{id:int}/dependencies", ChangeAsync);
        endpoint.WithTags("Observation blocks");
        endpoint.ProducesProblem(StatusCodes.Status403Forbidden);
        endpoint.ProducesProblem(StatusCodes.Status404NotFound);
        endpoint.ProducesProblem(StatusCodes.Status409Conflict);
        endpoint.ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        endpoint.RequireAuthorization(policy =>
        {
            policy.RequireRole(Roles.PrincipalInvestigator);
        });
        return app;
    }
}