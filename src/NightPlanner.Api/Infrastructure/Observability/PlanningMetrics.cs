using System.Diagnostics.Metrics;

namespace NightPlanner.Api.Infrastructure.Observability;

internal sealed class PlanningMetrics(IMeterFactory meterFactory)
{
    #region Static
    public const string MeterName = "NightPlanner.Planning";
    public const string DurationName = "nightplanner.planning.duration";
    #endregion

    #region Instance
    private readonly Histogram<double> duration = meterFactory.Create(MeterName).CreateHistogram<double>(
        name: DurationName,
        unit: "s",
        description: "Time to build the plans of a night from loaded data, for one or several sites."
    );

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