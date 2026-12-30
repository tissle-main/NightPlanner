using NightPlanner.Api.Infrastructure.Health;

namespace NightPlanner.Api.Infrastructure.Observability;

/// <summary>Logs every request and returns its correlation ID to the client.</summary>
/// <param name="thisNext">Rest of the request pipeline.</param>
/// <param name="thisTimeProvider">Source of the current time.</param>
/// <param name="thisLogger">Logger to write to.</param>
internal sealed partial class RequestLoggingMiddleware(
    RequestDelegate thisNext,
    TimeProvider thisTimeProvider,
    ILogger<RequestLoggingMiddleware> thisLogger
)
{
    #region Static
    /// <summary>Logs a completed request.</summary>
    /// <param name="logger">Logger to write to.</param>
    /// <param name="level">Level of the log entry.</param>
    /// <param name="method">HTTP method of the request.</param>
    /// <param name="path">Path of the request.</param>
    /// <param name="statusCode">HTTP status of the response.</param>
    /// <param name="elapsedMs">Time taken, in milliseconds.</param>
    /// <param name="userId">Identifier of the user; null for an anonymous request.</param>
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
    /// <summary>Runs the rest of the pipeline and logs the result.</summary>
    /// <param name="httpContext">Context of the HTTP request.</param>
    /// <returns>Task that completes when the response is ready.</returns>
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