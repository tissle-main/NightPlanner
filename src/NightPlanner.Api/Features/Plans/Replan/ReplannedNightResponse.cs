namespace NightPlanner.Api.Features.Plans.Replan;

internal sealed record ReplannedNightResponse(
    DateOnly Night,
    Guid PlanId,
    decimal PlanValueBefore,
    decimal PlanValueAfter,
    int Unchanged,
    IReadOnlyList<RemovedAssignmentResponse> Removed,
    IReadOnlyList<AddedAssignmentResponse> Added
);