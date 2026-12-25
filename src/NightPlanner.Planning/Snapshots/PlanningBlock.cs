using NightPlanner.Domain.Nights;
using NightPlanner.Domain.ObservationBlocks;

namespace NightPlanner.Planning.Snapshots;

public sealed record PlanningBlock(
    int Id,
    int? ProgramId,
    int TargetId,
    int DurationMinutes,
    IReadOnlyList<string> RequiredCapabilities,
    decimal MaxCloudCover,
    decimal MaxSeeing,
    DateTimeOffset? EarliestStart,
    DateTimeOffset? LatestStart,
    DateOnly SubmittedOn,
    ObservationBlockStatus Status,
    IReadOnlyList<PlanningDependency> Dependencies
)
{
    public int? SeriesId { get; init; }
    public NightRange? Nights { get; init; }
    public decimal? MaxMoonIllumination { get; init; }
    public double? MinMoonDistanceDeg { get; init; }
    public bool IsTimeCritical
    {
        get => EarliestStart is not null || Nights is not null;
    }
    public bool HasMoonLimits
    {
        get => MaxMoonIllumination is not null || MinMoonDistanceDeg is not null;
    }
    public bool IsTargetOfOpportunity
    {
        get => ProgramId is null;
    }
}