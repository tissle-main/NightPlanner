using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Forecasting;

/// <summary>Night of one site in the horizon.</summary>
/// <param name="SiteId">Site of the night.</param>
/// <param name="Snapshot">Planning data of the night.</param>
/// <param name="Published">Assignments of the published plan; null when there is no such plan.</param>
public sealed record ForecastNight(int SiteId, PlanningSnapshot Snapshot, IReadOnlyList<DraftAssignment>? Published);