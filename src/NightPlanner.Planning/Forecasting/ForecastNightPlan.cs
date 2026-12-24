namespace NightPlanner.Planning.Forecasting;

public sealed record ForecastNightPlan(
    int SiteId,
    DateOnly NightDate,
    IReadOnlyList<DraftAssignment>? Published,
    IReadOnlyList<DraftAssignment> Added,
    decimal PlanValue
);