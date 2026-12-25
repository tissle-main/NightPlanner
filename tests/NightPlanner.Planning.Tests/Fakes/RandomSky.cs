using NightPlanner.Domain.Moon;
using NightPlanner.Domain.Sites;
using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Tests.Fakes;

internal sealed record RandomSky(
    IReadOnlyList<MoonHour> Moon,
    IReadOnlyList<MaintenanceWindow> Maintenance,
    (decimal? MaxIllumination, double? MinDistance)[] Limits
)
{
    public PlanningBlock Limit(PlanningBlock block, int index)
    {
        (decimal? maxIllumination, double? minDistance) = Limits[index % Limits.Length];
        return block with
        {
            MaxMoonIllumination = maxIllumination,
            MinMoonDistanceDeg = minDistance,
        };
    }
}