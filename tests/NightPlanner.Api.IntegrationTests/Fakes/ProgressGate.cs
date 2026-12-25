using System.Diagnostics.Metrics;
using NightPlanner.Api.Jobs;

namespace NightPlanner.Api.IntegrationTests.Fakes;

internal sealed class ProgressGate : IDisposable
{
    #region Instance
    private readonly MeterListener listener = new();
    private readonly ManualResetEventSlim released = new();
    private readonly TaskCompletionSource reached = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly int minPercent;

    public Task Reached
    {
        get => this.reached.Task;
    }

    public ProgressGate(IMeterFactory meters, int minPercent)
    {
        //The job is held inside the metric it records, after the progress is stored and before a cancellation is looked for.
        //The scope of the meter tells this host from those of other tests.
        this.minPercent = minPercent;
        this.listener.InstrumentPublished = void(Instrument instrument, MeterListener meterListener) =>
        {
            if(IsProgressOfHost(instrument))
            {
                meterListener.EnableMeasurementEvents(instrument);
            }
        };
        this.listener.SetMeasurementEventCallback<int>(Hold);
        this.listener.Start();

        bool IsProgressOfHost(Instrument instrument)
        {
            return instrument.Name == JobMetrics.ProgressName && ReferenceEquals(instrument.Meter.Scope, meters);
        }
    }

    private void Hold(Instrument instrument, int percent, ReadOnlySpan<KeyValuePair<string, object?>> tags, object? state)
    {
        if(percent >= this.minPercent)
        {
            this.reached.TrySetResult();
            this.released.Wait();
        }
    }
    public void Release()
    {
        this.released.Set();
    }
    #endregion

    #region IDisposable
    public void Dispose()
    {
        Release();
        this.listener.Dispose();
    }
    #endregion
}