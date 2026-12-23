using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using NightPlanner.Api.Features.ObservationBlocks;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Security;
using NightPlanner.Api.Persistence;
using NightPlanner.Domain.Common;
using NightPlanner.Planning.Availability;

namespace NightPlanner.Api.Features.Availability;

internal static class AvailabilityEndpoint
{
    private const char CapabilitySeparator = ',';

    private static AvailabilityRequest ToRequest(AvailabilityQuery query)
    {
        //The interval checks its bounds. Capabilities come as repeated parameters or as one list: their names have no commas.
        TimeInterval range = new(query.From!.Value, query.To!.Value);
        IEnumerable<string> capabilities = (query.Capabilities ?? []).SelectMany(
            c => c.Split(CapabilitySeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        );
        return new AvailabilityRequest(
            From: range.Start,
            To: range.End,
            MinDurationMinutes: query.MinDuration!.Value,
            RequiredCapabilities: capabilities.ToList(),
            MaxCloudCover: query.MaxCloudCover,
            MaxSeeing: query.MaxSeeing,
            TargetId: query.TargetId
        );
    }
    private static async Task<Results<Ok<AvailabilityResponse>, ProblemHttpResult>> GetAsync(
        [AsParameters] AvailabilityQuery query,
        AppDbContext db,
        IValidator<AvailabilityQuery> validator,
        AvailabilityReader reader,
        CancellationToken cancellationToken
    )
    {
        ValidationResult validation = validator.Validate(query);
        if(!validation.IsValid)
        {
            return ProblemResults.ValidationFailed(RequestErrors.From(validation));
        }
        AvailabilityRequest request = ToRequest(query);
        if(request.TargetId is int targetId)
        {
            if(!await db.Targets.AnyAsync(t => t.Id == targetId, cancellationToken))
            {
                return ProblemResults.NotFound(ObservationBlockCodes.TargetNotFound, "Target", targetId);
            }
        }
        return TypedResults.Ok(await reader.ReadAsync(request, query.Limit, cancellationToken));
    }

    public static IEndpointRouteBuilder MapAvailabilityEndpoints(this IEndpointRouteBuilder app)
    {
        RouteHandlerBuilder endpoint = app.MapGet("/api/availability", GetAsync);
        endpoint.WithTags("Availability");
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