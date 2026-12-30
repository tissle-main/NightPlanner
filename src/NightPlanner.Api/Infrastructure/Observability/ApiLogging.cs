namespace NightPlanner.Api.Infrastructure.Observability;

/// <summary>Setup of logging.</summary>
internal static class ApiLogging
{
    /// <summary>Writes logs to the console as JSON with trace identifiers.</summary>
    /// <param name="logging">Logging to set up.</param>
    /// <returns>The same logging, so that calls can be chained.</returns>
    public static ILoggingBuilder AddApiLogging(this ILoggingBuilder logging)
    {
        //Scopes carry TraceId, which is the correlation ID of the request.
        logging.Configure(options =>
        {
            options.ActivityTrackingOptions = ActivityTrackingOptions.TraceId | ActivityTrackingOptions.SpanId;
        });
        logging.AddJsonConsole(options =>
        {
            options.IncludeScopes = true;
            options.UseUtcTimestamp = true;
            options.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffZ";
        });
        return logging;
    }
}