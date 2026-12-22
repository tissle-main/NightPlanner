using System.Security.Claims;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.ObservationBlocks;
using NightPlanner.Domain.Programs;

namespace NightPlanner.Api.Features.ObservationBlocks.ChangeDependencies;

internal static class ChangeDependenciesEndpoint
{
    private static async Task<Results<Ok<ObservationBlockResponse>, ForbidHttpResult, ProblemHttpResult>> ChangeAsync(
        int id,
        ChangeDependenciesRequest request,
        ClaimsPrincipal user,
        AppDbContext db,
        IAuthorizationService authorization,
        IValidator<ChangeDependenciesRequest> validator,
        ChangeDependenciesHandler handler,
        CancellationToken cancellationToken
    )
    {
        IQueryable<int?> owningProgramIds = db.ObservationBlocks.Where(o => o.Id == id).Select(o => (int?)o.ProgramId);
        int? programId = await owningProgramIds.SingleOrDefaultAsync(cancellationToken);
        if(programId is null)
        {
            return ProblemResults.NotFound(ObservationBlockCodes.NotFound, "Observation block", id);
        }
        ScienceProgram program = await db.Programs.AsNoTracking().SingleAsync(p => p.Id == programId, cancellationToken);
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
        DependencyChangeOutcome outcome = await handler.HandleAsync(id, programId.Value, request.Dependencies!, cancellationToken);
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