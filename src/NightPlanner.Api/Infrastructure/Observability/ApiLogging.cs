namespace NightPlanner.Api.Infrastructure.Observability;

internal static class ApiLogging
{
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