using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.TargetsOfOpportunity;

public sealed record PublishedNight(PlanningSnapshot Snapshot, IReadOnlyList<DraftAssignment> Assignments);