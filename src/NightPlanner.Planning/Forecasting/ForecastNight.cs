using NightPlanner.Planning.Snapshots;

namespace NightPlanner.Planning.Forecasting;

public sealed record ForecastNight(int SiteId, PlanningSnapshot Snapshot, IReadOnlyList<DraftAssignment>? Published);