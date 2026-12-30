using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Idempotency;
using NightPlanner.Api.Infrastructure.Security;

namespace NightPlanner.Api.Features.Plans.Publish;

/// <summary>Endpoint that publishes a draft.</summary>
internal static class PublishPlanEndpoint
{
    /// <summary>Publishes the draft; a repeated request with the same idempotency key gets the stored response.</summary>
    /// <param name="planId">Identifier of the plan.</param>
    /// <param name="idempotencyKey">Key by which a repeated request is recognized; null when it is not given.</param>
    /// <param name="user">Authenticated user of the request.</param>
    /// <param name="handler">Handler that does the work.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Response 200 with the plan, or an error response.</returns>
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

    /// <summary>Maps the endpoint.</summary>
    /// <param name="app">Builder to which the endpoints are added.</param>
    /// <returns>The same builder, so that calls can be chained.</returns>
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