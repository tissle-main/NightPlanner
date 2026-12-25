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

internal static class CreateMaintenanceWindowEndpoint
{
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