using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace NightPlanner.Api.IntegrationTests.Fakes;

internal sealed class LogCollector : ILoggerProvider, ISupportExternalScope
{
    #region Instance
    private readonly ConcurrentDictionary<string, TaskCompletionSource<LogEntry>> expected = new();
    private IExternalScopeProvider scopes = new LoggerExternalScopeProvider();

    public ConcurrentQueue<LogEntry> Entries { get; } = new();

    public void Add(LogEntry entry)
    {
        Entries.Enqueue(entry);
        foreach((string text, TaskCompletionSource<LogEntry> found) in this.expected)
        {
            if(entry.Message.Contains(text, StringComparison.Ordinal))
            {
                found.TrySetResult(entry);
            }
        }
    }
    public Task<LogEntry> Expect(string text)
    {
        //Has to be called before the event, so that a test can wait for it without a delay.
        return this.expected.GetOrAdd(text, _ => new TaskCompletionSource<LogEntry>(TaskCreationOptions.RunContinuationsAsynchronously)).Task;
    }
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