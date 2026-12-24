using NightPlanner.Domain.Series;
using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Forecasting;

internal sealed class SimulatedSeries(IReadOnlyList<ForecastSeries> series, DateOnly thisFrom)
{
    private readonly Dictionary<int, ForecastSeries> series = series.ToDictionary(s => s.Id);
    private readonly HashSet<int> missedBlocks = [];

    public bool HasFailed(int seriesId)
    {
        ForecastSeries current = this.series[seriesId];
        return CadenceSeries.IsFailed(current.InstanceCount, current.MissedCount);
    }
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