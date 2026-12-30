using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Features.ObservationBlocks;
using NightPlanner.Api.Features.Sites;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Idempotency;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.Persistence;

namespace NightPlanner.Api.Features.TargetsOfOpportunity;

/// <summary>Endpoint that inserts a target of opportunity into a published plan.</summary>
internal static class CreateTooEndpoint
{
    /// <summary>Returns a description of the request that differs for another body or site.</summary>
    /// <param name="siteId">Identifier of the site.</param>
    /// <param name="request">Body of the request.</param>
    /// <returns>A description of the request that differs for another body or site.</returns>
    private static string Describe(int siteId, CreateTooRequest request)
    {
        //The key belongs to the whole request: with another body it must not return the stored response.
        byte[] hash = SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(request, JsonSerializerOptions.Web));
        return FormattableString.Invariant($"create target of opportunity at site {siteId}: {Convert.ToHexStringLower(hash)}");
    }

    /// <summary>Validates the request and places the target; a repeated request with the same idempotency key gets the stored response.</summary>
    /// <param name="siteId">Identifier of the site.</param>
    /// <param name="request">Body of the request.</param>
    /// <param name="idempotencyKey">Key by which a repeated request is recognized; null when it is not given.</param>
    /// <param name="user">Authenticated user of the request.</param>
    /// <param name="db">Database of the application.</param>
    /// <param name="validator">Validator of the request.</param>
    /// <param name="handler">Handler that does the work.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Response 201 with the placed target, or an error response.</returns>
    private static async Task<Results<Created<TooResponse>, ProblemHttpResult>> CreateAsync(
        int siteId,
        CreateTooRequest request,
        [FromHeader(Name = IdempotentRequest.HeaderName)] string? idempotencyKey,
        ClaimsPrincipal user,
        AppDbContext db,
        IValidator<CreateTooRequest> validator,
        CreateTooHandler handler,
        CancellationToken cancellationToken
    )
    {
        if(!IdempotentRequest.IsValidKey(idempotencyKey))
        {
            return ProblemResults.Invalid(IdempotencyCodes.KeyInvalid, "The idempotency key is empty or too long.");
        }
        ValidationResult validation = validator.Validate(request);
        if(!validation.IsValid)
        {
            return ProblemResults.ValidationFailed(RequestErrors.From(validation));
        }
        if(!await db.Sites.AnyAsync(s => s.Id == siteId, cancellationToken))
        {
            return ProblemResults.NotFound(SitesEndpoints.SiteNotFoundCode, "Site", siteId);
        }
        if(!await db.Targets.AnyAsync(t => t.Id == request.TargetId, cancellationToken))
        {
            string message = FormattableString.Invariant($"Target {request.TargetId} was not found.");
            return ProblemResults.ValidationFailed([new RequestError("targetId", ObservationBlockCodes.TargetNotFound, message)]);
        }
        IdempotentRequest? idempotent = IdempotentRequest.From(idempotencyKey, user, Describe(siteId, request));
        TooOutcome outcome = await handler.HandleAsync(siteId, request, user.RequireUserId(), idempotent, cancellationToken);
        if(outcome.Created is null)
        {
            return ProblemResults.TooNotPlaceable(outcome.Rejections);
        }
        return TypedResults.Created(FormattableString.Invariant($"/api/observation-blocks/{outcome.Created.ObId}"), outcome.Created);
    }

    /// <summary>Maps the endpoint.</summary>
    /// <param name="app">Builder to which the endpoints are added.</param>
    /// <returns>The same builder, so that calls can be chained.</returns>
    public static IEndpointRouteBuilder MapCreateToo(this IEndpointRouteBuilder app)
    {
        RouteHandlerBuilder endpoint = app.MapPost("/api/sites/{siteId:int}/too", CreateAsync);
        endpoint.WithTags("Targets of opportunity");
        endpoint.ProducesProblem(StatusCodes.Status403Forbidden);
        endpoint.ProducesProblem(StatusCodes.Status404NotFound);
        endpoint.ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        endpoint.RequireAuthorization(policy =>
        {
            policy.RequireRole(Roles.Planner);
        });
        return app;
    }
}