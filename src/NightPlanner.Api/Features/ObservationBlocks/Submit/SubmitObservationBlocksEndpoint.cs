using System.Security.Claims;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Features.Programs;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Programs;

namespace NightPlanner.Api.Features.ObservationBlocks.Submit;

/// <summary>Endpoint that submits a batch of blocks to a program.</summary>
internal static class SubmitObservationBlocksEndpoint
{
    /// <summary>Checks the rights of the user and the request and saves the blocks.</summary>
    /// <param name="programId">Identifier of the program.</param>
    /// <param name="request">Body of the request.</param>
    /// <param name="user">Authenticated user of the request.</param>
    /// <param name="db">Database of the application.</param>
    /// <param name="authorization">Checks the rights of the user.</param>
    /// <param name="validator">Validator of the request.</param>
    /// <param name="handler">Handler that does the work.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Response 201 with the identifiers of the blocks, 403 when the user does not lead the program, or an error response.</returns>
    private static async Task<Results<Created<SubmitObservationBlocksResponse>, ForbidHttpResult, ProblemHttpResult>> SubmitAsync(
        int programId,
        SubmitObservationBlocksRequest request,
        ClaimsPrincipal user,
        AppDbContext db,
        IAuthorizationService authorization,
        IValidator<SubmitObservationBlocksRequest> validator,
        SubmitObservationBlocksHandler handler,
        CancellationToken cancellationToken
    )
    {
        ScienceProgram? program = await db.Programs.AsNoTracking().SingleOrDefaultAsync(p => p.Id == programId, cancellationToken);
        if(program is null)
        {
            return ProblemResults.NotFound(ProgramsEndpoints.ProgramNotFoundCode, "Program", programId);
        }
        AuthorizationResult access = await authorization.AuthorizeAsync(user, program, new ProgramOwnerRequirement());
        if(!access.Succeeded)
        {
            return TypedResults.Forbid();
        }
        ValidationResult validation = validator.Validate(request);
        if(!validation.IsValid)
        {
            return ProblemResults.ValidationFailed(RequestErrors.From(validation));
        }
        IReadOnlyList<NewObservationBlock> items = request.ObservationBlocks!;
        if(BatchCycle.Find(items) is IReadOnlyList<string> cycle)
        {
            return ProblemResults.DependencyCycle(cycle);
        }
        SubmissionOutcome outcome = await handler.HandleAsync(programId, items, user.RequireUserId(), cancellationToken);
        if(outcome.Errors.Count > 0)
        {
            return ProblemResults.ValidationFailed(outcome.Errors);
        }
        return TypedResults.Created(
            uri: FormattableString.Invariant($"/api/observation-blocks?programId={programId}"),
            value: new SubmitObservationBlocksResponse(outcome.Submitted)
        );
    }

    /// <summary>Maps the endpoint.</summary>
    /// <param name="app">Builder to which the endpoints are added.</param>
    /// <returns>The same builder, so that calls can be chained.</returns>
    public static IEndpointRouteBuilder MapSubmitObservationBlocks(this IEndpointRouteBuilder app)
    {
        RouteHandlerBuilder endpoint = app.MapPost("/api/programs/{programId:int}/observation-blocks", SubmitAsync);
        endpoint.WithTags("Observation blocks");
        endpoint.ProducesProblem(StatusCodes.Status403Forbidden);
        endpoint.ProducesProblem(StatusCodes.Status404NotFound);
        endpoint.ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        endpoint.RequireAuthorization(policy =>
        {
            policy.RequireRole(Roles.PrincipalInvestigator);
        });
        return app;
    }
}