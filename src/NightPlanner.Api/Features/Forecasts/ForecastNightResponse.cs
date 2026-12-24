namespace NightPlanner.Api.Features.Forecasts;

internal sealed record ForecastNightResponse(
    int SiteId,
    DateOnly Date,
    bool HasPublishedPlan,
    decimal PlanValue,
    IReadOnlyList<ForecastAssignmentResponse> Assignments
);