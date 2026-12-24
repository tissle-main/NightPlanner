using System.Security.Claims;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Http.HttpResults;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Security;

namespace NightPlanner.Api.Features.Plans.ChangeAssignments;

internal static class ChangeAssignmentsEndpoint
{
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