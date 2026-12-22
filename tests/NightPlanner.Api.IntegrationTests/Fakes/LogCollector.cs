using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace NightPlanner.Api.IntegrationTests.Fakes;

internal sealed class LogCollector : ILoggerProvider, ISupportExternalScope
{
    #region Instance
    private IExternalScopeProvider scopes = new LoggerExternalScopeProvider();

    public ConcurrentQueue<LogEntry> Entries { get; } = new();

    public string? FindTraceId()
    {
        string? traceId = null;
        this.scopes.ForEachScope(
            callback: void(object? scope, object? _) =>
            {
                if(scope is IEnumerable<KeyValuePair<string, object?>> values)
                {
                    traceId ??= values.FirstOrDefault(v => v.Key == "TraceId").Value?.ToString();
                }
            },
            state: (object?)null
        );
        return traceId;
    }
    #endregion

    #region ILoggerProvider
    public ILogger CreateLogger(string categoryName)
    {
        return new CollectingLogger(this);
    }
    public void Dispose()
    {
    }
    #endregion

    #region ISupportExternalScope
    public void SetScopeProvider(IExternalScopeProvider scopeProvider)
    {
        this.scopes = scopeProvider;
    }
    #endregion
}