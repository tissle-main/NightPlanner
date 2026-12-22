namespace NightPlanner.Api.Features.Plans;

internal sealed record PlanResponse(
    Guid PlanId,
    int SiteId,
    DateOnly Night,
    string Status,
    string? Strategy,
    DateTimeOffset? PublishedAt,
    decimal PlanValue,
    IReadOnlyList<PlanAssignmentResponse> Assignments,
    UnscheduledResponse Unscheduled,
    long? ElapsedMs
);