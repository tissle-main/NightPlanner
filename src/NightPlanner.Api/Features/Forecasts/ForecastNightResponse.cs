namespace NightPlanner.Api.Features.Forecasts;

/// <summary>Night of a forecast.</summary>
/// <param name="SiteId">Site of the night.</param>
/// <param name="Date">Date of the night.</param>
/// <param name="HasPublishedPlan">Whether the night already has a published plan.</param>
/// <param name="PlanValue">Value of all the assignments.</param>
/// <param name="Assignments">Published and added assignments.</param>
internal sealed record ForecastNightResponse(
    int SiteId,
    DateOnly Date,
    bool HasPublishedPlan,
    decimal PlanValue,
    IReadOnlyList<ForecastAssignmentResponse> Assignments
);