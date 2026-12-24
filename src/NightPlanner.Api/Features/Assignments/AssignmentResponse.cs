namespace NightPlanner.Api.Features.Assignments;

internal sealed record AssignmentResponse(
    int AssignmentId,
    Guid PlanId,
    int ObId,
    string Status,
    int FailedAttempts,
    DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt
);