namespace NightPlanner.Api.Jobs;

/// <summary>Wakes up workers in the same process when a job is added.</summary>
internal sealed class JobSignal : IDisposable
{
    #region Instance
    /// <summary>Counts the signals that have not been received.</summary>
    private readonly SemaphoreSlim enqueued = new(0);

    /// <summary>Wakes up one worker.</summary>
    public void Notify()
    {
        this.enqueued.Release();
    }

    /// <summary>Waits for a signal or for the end of the timeout.</summary>
    /// <param name="timeout">Longest time to wait.</param>
    /// <param name="cancellationToken">Token that cancels the operation.</param>
    /// <returns>Task that completes when the work is done.</returns>
    public async Task WaitAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        await this.enqueued.WaitAsync(timeout, cancellationToken);
    }
    #endregion

    #region IDisposable
    /// <inheritdoc />
    public void Dispose()
    {
        this.enqueued.Dispose();
    }
    #endregion
}