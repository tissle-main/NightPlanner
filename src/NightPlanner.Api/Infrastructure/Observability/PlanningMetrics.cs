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
        description: "Time to build a night plan from loaded data."
    );

    public void RecordPlanned(TimeSpan elapsed, string strategy)
    {
        this.duration.Record(elapsed.TotalSeconds, new KeyValuePair<string, object?>("strategy", strategy));
    }
    #endregion
}