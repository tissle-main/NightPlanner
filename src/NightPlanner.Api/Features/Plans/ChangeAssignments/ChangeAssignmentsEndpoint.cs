using System.Security.Claims;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Http.HttpResults;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Security;

namespace NightPlanner.Api.Features.Plans.ChangeAssignments;

/// <summary>Endpoint for manual changes of a published plan.</summary>
internal static class ChangeAssignmentsEndpoint
{
    /// <summary>Validates the request and applies the changes.</summary>
    /// <param name="planId">Identifier of the plan.</param>
    /// <param name="request">Body of the request.</param>
    /// <param name="user">Authenticated user of the request.</param>
    /// <param name="validator">Validator of the request.</param>
    /// <param name="handler">Handler that does the work.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Response 200 with the plan, or an error response.</returns>
    private static async Task<Results<Ok<PlanResponse>, ProblemHttpResult>> ChangeAsync(
        Guid planId,
        ChangeAssignmentsRequest request,
        ClaimsPrincipal user,
        IValidator<ChangeAssignmentsRequest> validator,
        ChangeAssignmentsHandler handler,
        CancellationToken cancellationToken
    )
    {
        ValidationResult validation = validator.Validate(request);
        if(!validation.IsValid)
        {
            return ProblemResults.ValidationFailed(RequestErrors.From(validation));
        }
        PlanChangeOutcome outcome = await handler.HandleAsync(planId, request, user.RequireUserId(), cancellationToken);
        return outcome.ToResult(planId);
    }

    /// <summary>Maps the endpoint.</summary>
    /// <param name="app">Builder to which the endpoints are added.</param>
    /// <returns>The same builder, so that calls can be chained.</returns>
    public static IEndpointRouteBuilder MapChangeAssignments(this IEndpointRouteBuilder app)
    {
        RouteHandlerBuilder endpoint = app.MapPatch("/api/plans/{planId:guid}/assignments", ChangeAsync);
        endpoint.WithTags("Plans");
        endpoint.ProducesProblem(StatusCodes.Status403Forbidden);
        endpoint.ProducesProblem(StatusCodes.Status404NotFound);
        endpoint.ProducesProblem(StatusCodes.Status409Conflict);
        endpoint.ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        endpoint.RequireAuthorization(policy =>
        {
            policy.RequireRole(Roles.Planner);
        });
        return app;
    }
}