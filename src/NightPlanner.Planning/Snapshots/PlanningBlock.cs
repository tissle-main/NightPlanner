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
    public bool IsTargetOfOpportunity
    {
        get => ProgramId is null;
    }
}