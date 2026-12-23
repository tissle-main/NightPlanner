using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning;

public sealed record PublishedNight(PlanningSnapshot Snapshot, IReadOnlyList<DraftAssignment> Assignments);