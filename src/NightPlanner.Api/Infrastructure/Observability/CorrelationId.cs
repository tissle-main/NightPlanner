using System.Diagnostics;

namespace NightPlanner.Api.Infrastructure.Observability;

/// <summary>Identifier that connects a request with its logs.</summary>
internal static class CorrelationId
{
    /// <summary>Name of the response header with the identifier.</summary>
    public const string HeaderName = "X-Correlation-ID";

    /// <summary>Returns the identifier of the request.</summary>
    /// <param name="httpContext">Context of the HTTP request.</param>
    /// <returns>The identifier of the request.</returns>
    public static string Get(HttpContext httpContext)
    {
        return Activity.Current?.TraceId.ToHexString() ?? httpContext.TraceIdentifier;
    }
}