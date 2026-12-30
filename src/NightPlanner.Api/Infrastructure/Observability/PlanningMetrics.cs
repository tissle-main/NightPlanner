using System.Diagnostics.Metrics;

namespace NightPlanner.Api.Infrastructure.Observability;

/// <summary>Metrics of the planning.</summary>
/// <param name="meterFactory">Creates the meter of the metrics.</param>
internal sealed class PlanningMetrics(IMeterFactory meterFactory)
{
    #region Static
    /// <summary>Name of the meter.</summary>
    public const string MeterName = "NightPlanner.Planning";

    /// <summary>Name of the metric with the planning time.</summary>
    public const string DurationName = "nightplanner.planning.duration";
    #endregion

    #region Instance
    /// <summary>Distribution of the planning time.</summary>
    private readonly Histogram<double> duration = meterFactory.Create(MeterName).CreateHistogram<double>(
        name: DurationName,
        unit: "s",
        description: "Time to build the plans of a night from loaded data, for one or several sites."
    );

    /// <summary>Records the time of one calculation.</summary>
    /// <param name="elapsed">Time taken.</param>
    /// <param name="strategy">Name of the planning strategy.</param>
    /// <param name="orderOptimized">Whether the order of observations was optimized.</param>
    /// <param name="sites">Number of planned sites.</param>
    public void RecordPlanned(TimeSpan elapsed, string strategy, bool orderOptimized, int sites)
    {
        this.duration.Record(
            value: elapsed.TotalSeconds,
            tag1: new KeyValuePair<string, object?>("strategy", strategy),
            tag2: new KeyValuePair<string, object?>("order_optimized", orderOptimized),
            tag3: new KeyValuePair<string, object?>("sites", sites)
        );
    }
    #endregion
}