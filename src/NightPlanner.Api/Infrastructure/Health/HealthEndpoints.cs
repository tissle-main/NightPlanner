using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace NightPlanner.Api.Infrastructure.Health;

internal static class HealthEndpoints
{
    public const string BasePath = "/health";
    public const string ReadyTag = "ready";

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