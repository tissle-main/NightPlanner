using Microsoft.AspNetCore.Http.HttpResults;
using NightPlanner.Api.Infrastructure.Security;

namespace NightPlanner.Api.Features.NightConfigurations.Propose;

/// <summary>Endpoint that proposes which instruments to install.</summary>
internal static class ProposeConfigurationEndpoint
{
    /// <summary>Returns a proposal and changes nothing.</summary>
    /// <param name="date">Date of the night.</param>
    /// <param name="handler">Handler that does the work.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Response 200 with the proposal, or an error response.</returns>
    private static async Task<Results<Ok<ConfigurationProposalResponse>, ProblemHttpResult>> ProposeAsync(
        DateOnly date,
        ProposeConfigurationHandler handler,
        CancellationToken cancellationToken
    )
    {
        ConfigurationProposalResponse? proposal = await handler.HandleAsync(date, cancellationToken);
        return proposal is null ? NightConfigurationEndpoint.NightNotFound(date) : TypedResults.Ok(proposal);
    }

    /// <summary>Maps the endpoint.</summary>
    /// <param name="app">Builder to which the endpoints are added.</param>
    /// <returns>The same builder, so that calls can be chained.</returns>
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