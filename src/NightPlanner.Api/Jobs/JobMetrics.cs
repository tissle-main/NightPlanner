using System.Diagnostics.Metrics;

namespace NightPlanner.Api.Jobs;

internal sealed class JobMetrics
{
    #region Static
    public const string MeterName = "NightPlanner.Jobs";
    public const string QueueSizeName = "nightplanner.jobs.queue.size";
    public const string ProgressName = "nightplanner.jobs.progress";
    public const string DurationName = "nightplanner.jobs.duration";
    #endregion

    #region Instance
    private readonly Gauge<int> queueSize;
    private readonly Gauge<int> progress;
    private readonly Histogram<double> duration;

    public JobMetrics(IMeterFactory meterFactory)
    {
        Meter meter = meterFactory.Create(MeterName);
        this.queueSize = meter.CreateGauge<int>(QueueSizeName, unit: "{job}", description: "Jobs that are waiting or running.");
        this.progress = meter.CreateGauge<int>(ProgressName, unit: "%", description: "Progress of the running job of the type.");
        this.duration = meter.CreateHistogram<double>(DurationName, unit: "s", description: "Time of one attempt to run a job.");
    }

    public void RecordQueueSize(string type, int count)
    {
        this.queueSize.Record(count, new KeyValuePair<string, object?>("type", type));
    }
    public void RecordProgress(string type, int percent)
    {
        this.progress.Record(percent, new KeyValuePair<string, object?>("type", type));
    }
    public void RecordRun(string type, JobStatus status, TimeSpan elapsed)
    {
        this.duration.Record(
            value: elapsed.TotalSeconds,
            tag1: new KeyValuePair<string, object?>("type", type),
            tag2: new KeyValuePair<string, object?>("status", status.ToString())
        );
    }
    #endregion
}