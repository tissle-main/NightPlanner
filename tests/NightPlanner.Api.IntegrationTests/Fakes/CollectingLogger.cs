using Microsoft.Extensions.Logging;

namespace NightPlanner.Api.IntegrationTests.Fakes;

internal sealed class CollectingLogger(LogCollector thisCollector) : ILogger
{
    #region ILogger
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull
    {
        return null;
    }
    public bool IsEnabled(LogLevel logLevel)
    {
        return true;
    }
    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter
    )
    {
        thisCollector.Entries.Enqueue(new LogEntry(logLevel, formatter(state, exception), thisCollector.FindTraceId()));
    }
    #endregion
}