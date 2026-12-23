namespace NightPlanner.Api.Jobs;

internal sealed class JobSignal : IDisposable
{
    #region Instance
    private readonly SemaphoreSlim enqueued = new(0);

    public void Notify()
    {
        this.enqueued.Release();
    }
    public async Task WaitAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        await this.enqueued.WaitAsync(timeout, cancellationToken);
    }
    #endregion

    #region IDisposable
    public void Dispose()
    {
        this.enqueued.Dispose();
    }
    #endregion
}