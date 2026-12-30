using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace NightPlanner.Api.Infrastructure.Health;

/// <summary>Endpoints that report the state of the service.</summary>
internal static class HealthEndpoints
{
    /// <summary>Common beginning of the addresses.</summary>
    public const string BasePath = "/health";

    /// <summary>Tag of the checks needed to accept requests.</summary>
    public const string ReadyTag = "ready";

    /// <summary>Maps a check that the process is alive and a check that it is ready for requests.</summary>
    /// <param name="app">Builder to which the endpoints are added.</param>
    /// <returns>The same builder, so that calls can be chained.</returns>
    public static IEndpointRouteBuilder MapHealthEndpoints(this IEndpointRouteBuilder app)
    {
        HealthCheckOptions liveOptions = new()
        {
            Predicate = bool(HealthCheckRegistration _) =>
            {
                return false;
            },
        };
        HealthCheckOptions readyOptions = new()
        {
            Predicate = bool(HealthCheckRegistration registration) =>
            {
                return registration.Tags.Contains(ReadyTag);
            },
        };
        app.MapHealthChecks(BasePath + "/live", liveOptions).AllowAnonymous();
        app.MapHealthChecks(BasePath + "/ready", readyOptions).AllowAnonymous();
        return app;
    }
}