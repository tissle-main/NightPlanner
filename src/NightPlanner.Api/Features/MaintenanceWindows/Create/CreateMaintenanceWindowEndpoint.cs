using System.Security.Claims;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Features.Telescopes;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.Persistence;

namespace NightPlanner.Api.Features.MaintenanceWindows.Create;

/// <summary>Endpoint that adds a maintenance window.</summary>
internal static class CreateMaintenanceWindowEndpoint
{
    /// <summary>Validates the request and adds the window.</summary>
    /// <param name="telescopeId">Identifier of the telescope.</param>
    /// <param name="request">Body of the request.</param>
    /// <param name="user">Authenticated user of the request.</param>
    /// <param name="db">Database of the application.</param>
    /// <param name="validator">Validator of the request.</param>
    /// <param name="handler">Handler that does the work.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Response 201 with the added window and the changes of the plans, or an error response.</returns>
    private static async Task<Results<Created<CreatedMaintenanceWindowResponse>, ProblemHttpResult>> CreateAsync(
        int telescopeId,
        CreateMaintenanceWindowRequest request,
        ClaimsPrincipal user,
        AppDbContext db,
        IValidator<CreateMaintenanceWindowRequest> validator,
        CreateMaintenanceWindowHandler handler,
        CancellationToken cancellationToken
    )
    {
        ValidationResult validation = validator.Validate(request);
        if(!validation.IsValid)
        {
            return ProblemResults.ValidationFailed(RequestErrors.From(validation));
        }
        if(!await db.Telescopes.AnyAsync(t => t.Id == telescopeId, cancellationToken))
        {
            return ProblemResults.NotFound(TelescopesEndpoints.TelescopeNotFoundCode, "Telescope", telescopeId);
        }
        CreatedMaintenanceWindowResponse created = await handler.HandleAsync(telescopeId, request, user.RequireUserId(), cancellationToken);
        return TypedResults.Created(BrowseMaintenanceWindowsEndpoint.PathOf(telescopeId), created);
    }

    /// <summary>Maps the endpoint.</summary>
    /// <param name="app">Builder to which the endpoints are added.</param>
    /// <returns>The same builder, so that calls can be chained.</returns>
    public static IEndpointRouteBuilder MapCreateMaintenanceWindow(this IEndpointRouteBuilder app)
    {
        RouteHandlerBuilder endpoint = app.MapPost("/api/telescopes/{telescopeId:int}/maintenance-windows", CreateAsync);
        endpoint.WithTags("Maintenance windows");
        endpoint.ProducesProblem(StatusCodes.Status403Forbidden);
        endpoint.ProducesProblem(StatusCodes.Status404NotFound);
        endpoint.ProducesProblem(StatusCodes.Status409Conflict);
        endpoint.ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        endpoint.RequireAuthorization(policy =>
        {
            policy.RequireRole(Roles.Operator);
        });
        return app;
    }
}