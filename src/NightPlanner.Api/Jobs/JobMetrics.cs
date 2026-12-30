using System.Diagnostics.Metrics;

namespace NightPlanner.Api.Jobs;

/// <summary>Metrics of background jobs.</summary>
internal sealed class JobMetrics
{
    #region Static
    /// <summary>Name of the meter.</summary>
    public const string MeterName = "NightPlanner.Jobs";

    /// <summary>Name of the metric with the size of the queue.</summary>
    public const string QueueSizeName = "nightplanner.jobs.queue.size";

    /// <summary>Name of the metric with the progress.</summary>
    public const string ProgressName = "nightplanner.jobs.progress";

    /// <summary>Name of the metric with the time of a run.</summary>
    public const string DurationName = "nightplanner.jobs.duration";
    #endregion

    #region Instance
    /// <summary>Number of unfinished jobs.</summary>
    private readonly Gauge<int> queueSize;

    /// <summary>Progress of the running job.</summary>
    private readonly Gauge<int> progress;

    /// <summary>Distribution of the time of a run.</summary>
    private readonly Histogram<double> duration;

    /// <summary>Creates the metrics.</summary>
    /// <param name="meterFactory">Creates the meter of the metrics.</param>
    public JobMetrics(IMeterFactory meterFactory)
    {
        Meter meter = meterFactory.Create(MeterName);
        this.queueSize = meter.CreateGauge<int>(QueueSizeName, unit: "{job}", description: "Jobs that are waiting or running.");
        this.progress = meter.CreateGauge<int>(ProgressName, unit: "%", description: "Progress of the running job of the type.");
        this.duration = meter.CreateHistogram<double>(DurationName, unit: "s", description: "Time of one attempt to run a job.");
    }

    /// <summary>Records the number of unfinished jobs of the type.</summary>
    /// <param name="type">Type of the job.</param>
    /// <param name="count">Number of unfinished jobs.</param>
    public void RecordQueueSize(string type, int count)
    {
        this.queueSize.Record(count, new KeyValuePair<string, object?>("type", type));
    }

    /// <summary>Records the progress of the running job of the type.</summary>
    /// <param name="type">Type of the job.</param>
    /// <param name="percent">Completed part, in percent.</param>
    public void RecordProgress(string type, int percent)
    {
        this.progress.Record(percent, new KeyValuePair<string, object?>("type", type));
    }

    /// <summary>Records the time and the result of an attempt.</summary>
    /// <param name="type">Type of the job.</param>
    /// <param name="status">Status after the attempt.</param>
    /// <param name="elapsed">Time taken.</param>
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