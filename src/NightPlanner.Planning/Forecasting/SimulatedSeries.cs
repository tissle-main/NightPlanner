using NightPlanner.Domain.Series;
using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Forecasting;

/// <summary>Follows missed instances of series during a forecast.</summary>
/// <param name="series">Series at the start of the horizon.</param>
/// <param name="thisFrom">First night of the horizon.</param>
internal sealed class SimulatedSeries(IReadOnlyList<ForecastSeries> series, DateOnly thisFrom)
{
    /// <summary>Current state of each series.</summary>
    private readonly Dictionary<int, ForecastSeries> series = series.ToDictionary(s => s.Id);

    /// <summary>Instances already counted as missed.</summary>
    private readonly HashSet<int> missedBlocks = [];

    /// <summary>Tells whether too many instances of the series were missed.</summary>
    /// <param name="seriesId">Identifier of the series.</param>
    /// <returns><c>true</c> if too many instances of the series were missed; otherwise, <c>false</c>.</returns>
    public bool HasFailed(int seriesId)
    {
        ForecastSeries current = this.series[seriesId];
        return CadenceSeries.IsFailed(current.InstanceCount, current.MissedCount);
    }

    /// <summary>Counts the unplanned instances whose last night is before the given one.</summary>
    /// <param name="unplanned">Blocks that have no place yet.</param>
    /// <param name="night">Date up to which the nights have passed, exclusive.</param>
    public void Expire(IEnumerable<PlanningBlock> unplanned, DateOnly night)
    {
        //Nothing is known about the nights before the horizon, so an instance that had to be observed then does not count as missed.
        foreach(PlanningBlock block in unplanned.Where(IsOver))
        {
            if(this.missedBlocks.Add(block.Id))
            {
                ForecastSeries current = this.series[block.SeriesId!.Value];
                this.series[current.Id] = current with
                {
                    MissedCount = current.MissedCount + 1,
                };
            }
        }

        bool IsOver(PlanningBlock block)
        {
            return block.Nights is not null && block.Nights.Last >= thisFrom && block.Nights.Last < night;
        }
    }
}