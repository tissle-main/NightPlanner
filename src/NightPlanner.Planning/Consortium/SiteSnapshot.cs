using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Consortium;

public sealed record SiteSnapshot(int SiteId, PlanningSnapshot Snapshot);