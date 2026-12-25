using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Http.HttpResults;
using NightPlanner.Api.Infrastructure.Errors;
using NightPlanner.Api.Infrastructure.Security;

namespace NightPlanner.Api.Features.NightConfigurations.Change;

internal static class ChangeConfigurationEndpoint
{
    private static async Task<Results<Ok<NightConfigurationResponse>, ProblemHttpResult>> ChangeAsync(
        int siteId,
        DateOnly date,
        ChangeConfigurationRequest request,
        IValidator<ChangeConfigurationRequest> validator,
        ChangeConfigurationHandler handler,
        CancellationToken cancellationToken
    )
    {
        ValidationResult validation = validator.Validate(request);
        if(!validation.IsValid)
        {
            return ProblemResults.ValidationFailed(RequestErrors.From(validation));
        }
        ConfigurationOutcome outcome = await handler.HandleAsync(siteId, date, request.Installations!, cancellationToken);
        if(outcome.Configuration is not null)
        {
            return TypedResults.Ok(outcome.Configuration);
        }
        if(outcome.Errors.Count > 0)
        {
            return ProblemResults.ValidationFailed(outcome.Errors);
        }
        return outcome.Violations.Count > 0 ? ProblemResults.PlanConflict(outcome.Violations) : NightConfigurationEndpoint.NightNotFound(date);
    }

    public static IEndpointRouteBuilder MapChangeConfiguration(this IEndpointRouteBuilder app)
    {
        RouteHandlerBuilder endpoint = app.MapPut(NightConfigurationEndpoint.Path, ChangeAsync);
        endpoint.WithTags("Night configuration");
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