using System.Diagnostics;

namespace NightPlanner.Api.Infrastructure.Observability;

internal static class CorrelationId
{
    public const string HeaderName = "X-Correlation-ID";

    public static string Get(HttpContext httpContext)
    {
        return Activity.Current?.TraceId.ToHexString() ?? httpContext.TraceIdentifier;
    }
}