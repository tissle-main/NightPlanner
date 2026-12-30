namespace NightPlanner.Planning.Forecasting;

/// <summary>Simulated plan of one night.</summary>
/// <param name="SiteId">Site of the night.</param>
/// <param name="NightDate">Date of the night.</param>
/// <param name="Published">Assignments of the published plan; null when there is no such plan.</param>
/// <param name="Added">Assignments added by the simulation.</param>
/// <param name="PlanValue">Value of all the assignments together.</param>
public sealed record ForecastNightPlan(
    int SiteId,
    DateOnly NightDate,
    IReadOnlyList<DraftAssignment>? Published,
    IReadOnlyList<DraftAssignment> Added,
    decimal PlanValue
);