using NightPlanner.Api.Infrastructure.Health;

namespace NightPlanner.Api.Infrastructure.Observability;

internal sealed partial class RequestLoggingMiddleware(
    RequestDelegate thisNext,
    TimeProvider thisTimeProvider,
    ILogger<RequestLoggingMiddleware> thisLogger
)
{
    #region Static
    [LoggerMessage(Message = "{Method} {Path} responded {StatusCode} in {ElapsedMs:F1} ms for user {UserId}")]
    private static partial void LogCompleted(
        ILogger logger,
        LogLevel level,
        string method,
        string? path,
        int statusCode,
        double elapsedMs,
        string? userId
    );
    #endregion

    #region Instance
    public async Task InvokeAsync(HttpContext httpContext)
    {
        long started = thisTimeProvider.GetTimestamp();
        string correlationId = CorrelationId.Get(httpContext);

        //The exception handler clears the headers, so they are set just before the response starts.
        httpContext.Response.OnStarting(Task() =>
        {
            httpContext.Response.Headers[CorrelationId.HeaderName] = correlationId;
            return Task.CompletedTask;
        });
        string? path = httpContext.Request.Path.Value;
        try
        {
            await thisNext(httpContext);
        }
        finally
        {
            double elapsedMs = thisTimeProvider.GetElapsedTime(started).TotalMilliseconds;
            bool isHealthCheck = httpContext.Request.Path.StartsWithSegments(HealthEndpoints.BasePath);
            LogCompleted(
                logger: thisLogger,
                level: isHealthCheck ? LogLevel.Debug : LogLevel.Information,
                method: httpContext.Request.Method,
                path: path,
                statusCode: httpContext.Response.StatusCode,
                elapsedMs: elapsedMs,
                userId: httpContext.User.Identity?.Name
            );
        }
    }
    #endregion
}