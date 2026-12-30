using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Consortium;

/// <summary>Planning data of one site.</summary>
/// <param name="SiteId">Site the data is for.</param>
/// <param name="Snapshot">Data of its night.</param>
public sealed record SiteSnapshot(int SiteId, PlanningSnapshot Snapshot);