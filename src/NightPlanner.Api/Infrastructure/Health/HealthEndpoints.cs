using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace NightPlanner.Api.Infrastructure.Health;

internal static class HealthEndpoints
{
    public const string ReadyTag = "ready";

    public static IEndpointRouteBuilder MapHealthEndpoints(this IEndpointRouteBuilder app)
    {
        //Liveness runs no checks: the process answering is enough.
        HealthCheckOptions liveOptions = new()
        {
            Predicate = static bool(HealthCheckRegistration _) =>
            {
                return false;
            },
        };
        HealthCheckOptions readyOptions = new()
        {
            Predicate = static bool(HealthCheckRegistration registration) =>
            {
                return registration.Tags.Contains(ReadyTag);
            },
        };
        app.MapHealthChecks("/health/live", liveOptions);
        app.MapHealthChecks("/health/ready", readyOptions);
        return app;
    }
}