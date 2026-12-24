using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Idempotency;
using NightPlanner.Api.Infrastructure.Security;

namespace NightPlanner.Api.Features.Plans.Publish;

internal static class PublishPlanEndpoint
{
    private static async Task<Results<Ok<PlanResponse>, ProblemHttpResult>> PublishAsync(
        Guid planId,
        [FromHeader(Name = IdempotentRequest.HeaderName)] string? idempotencyKey,
        ClaimsPrincipal user,
        PublishPlanHandler handler,
        CancellationToken cancellationToken
    )
    {
        if(!IdempotentRequest.IsValidKey(idempotencyKey))
        {
            return ProblemResults.Invalid(IdempotencyCodes.KeyInvalid, "The idempotency key is empty or too long.");
        }
        IdempotentRequest? idempotent = IdempotentRequest.From(idempotencyKey, user, $"publish plan {planId}");
        PlanChangeOutcome outcome = await handler.HandleAsync(planId, user.RequireUserId(), idempotent, cancellationToken);
        return outcome.ToResult(planId);
    }

    public static IEndpointRouteBuilder MapPublishPlan(this IEndpointRouteBuilder app)
    {
        RouteHandlerBuilder endpoint = app.MapPost("/api/plans/{planId:guid}/publish", PublishAsync);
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