using Microsoft.AspNetCore.Http.HttpResults;
using NightPlanner.Api.Infrastructure.Security;

namespace NightPlanner.Api.Features.NightConfigurations.Propose;

internal static class ProposeConfigurationEndpoint
{
    private static async Task<Results<Ok<ConfigurationProposalResponse>, ProblemHttpResult>> ProposeAsync(
        DateOnly date,
        ProposeConfigurationHandler handler,
        CancellationToken cancellationToken
    )
    {
        ConfigurationProposalResponse? proposal = await handler.HandleAsync(date, cancellationToken);
        return proposal is null ? NightConfigurationEndpoint.NightNotFound(date) : TypedResults.Ok(proposal);
    }

    public static IEndpointRouteBuilder MapProposeConfiguration(this IEndpointRouteBuilder app)
    {
        RouteHandlerBuilder endpoint = app.MapPost("/api/nights/{date}/configuration-proposal", ProposeAsync);
        endpoint.WithTags("Night configuration");
        endpoint.ProducesProblem(StatusCodes.Status403Forbidden);
        endpoint.ProducesProblem(StatusCodes.Status404NotFound);
        endpoint.ProducesProblem(StatusCodes.Status409Conflict);
        endpoint.RequireAuthorization(policy =>
        {
            policy.RequireRole(Roles.Planner, Roles.Operator);
        });
        return app;
    }
}