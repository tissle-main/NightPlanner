namespace NightPlanner.Api.Features.WeatherUpdates;

internal sealed record ReplannedNightResponse(
    DateOnly Night,
    Guid PlanId,
    decimal PlanValueBefore,
    decimal PlanValueAfter,
    int Unchanged,
    IReadOnlyList<RemovedAssignmentResponse> Removed,
    IReadOnlyList<AddedAssignmentResponse> Added
);