using System.Security.Claims;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Features.ObservationBlocks;
using NightPlanner.Api.Features.Programs;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Programs;

namespace NightPlanner.Api.Features.Series.Submit;

/// <summary>Endpoint that submits a series to a program.</summary>
internal static class SubmitSeriesEndpoint
{
    /// <summary>Checks the rights of the user and the request and saves the series.</summary>
    /// <param name="programId">Identifier of the program.</param>
    /// <param name="request">Body of the request.</param>
    /// <param name="user">Authenticated user of the request.</param>
    /// <param name="db">Database of the application.</param>
    /// <param name="authorization">Checks the rights of the user.</param>
    /// <param name="validator">Validator of the request.</param>
    /// <param name="handler">Handler that does the work.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Response 201 with the series, 403 when the user does not lead the program, or an error response.</returns>
    private static async Task<Results<Created<SeriesResponse>, ForbidHttpResult, ProblemHttpResult>> SubmitAsync(
        int programId,
        SubmitSeriesRequest request,
        ClaimsPrincipal user,
        AppDbContext db,
        IAuthorizationService authorization,
        IValidator<SubmitSeriesRequest> validator,
        SubmitSeriesHandler handler,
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
        int targetId = request.TargetId!.Value;
        if(!await db.Targets.AnyAsync(t => t.Id == targetId, cancellationToken))
        {
            return ProblemResults.Invalid(ObservationBlockCodes.TargetNotFound, FormattableString.Invariant($"Target {targetId} was not found."));
        }
        SeriesResponse series = await handler.HandleAsync(programId, request, user.RequireUserId(), cancellationToken);
        return TypedResults.Created(SeriesEndpoint.PathOf(series.Id), series);
    }

    /// <summary>Maps the endpoint.</summary>
    /// <param name="app">Builder to which the endpoints are added.</param>
    /// <returns>The same builder, so that calls can be chained.</returns>
    public static IEndpointRouteBuilder MapSubmitSeries(this IEndpointRouteBuilder app)
    {
        RouteHandlerBuilder endpoint = app.MapPost("/api/programs/{programId:int}/series", SubmitAsync);
        endpoint.WithTags("Series");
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