namespace NightPlanner.Api.Features.Assignments;

/// <summary>State of an assignment after a change.</summary>
/// <param name="AssignmentId">Identifier of the assignment.</param>
/// <param name="PlanId">Plan of the assignment.</param>
/// <param name="ObId">Assigned observation block.</param>
/// <param name="Status">New status of the block.</param>
/// <param name="FailedAttempts">Number of failed attempts.</param>
/// <param name="StartedAt">Actual start; null when the observation has not started.</param>
/// <param name="CompletedAt">Actual end; null when the observation is not completed.</param>
internal sealed record AssignmentResponse(
    int AssignmentId,
    Guid PlanId,
    int ObId,
    string Status,
    int FailedAttempts,
    DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt
);