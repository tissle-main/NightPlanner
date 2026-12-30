using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning;

/// <summary>Night with a published plan.</summary>
/// <param name="Snapshot">Planning data of the night.</param>
/// <param name="Assignments">Assignments of the published plan.</param>
public sealed record PublishedNight(PlanningSnapshot Snapshot, IReadOnlyList<DraftAssignment> Assignments);