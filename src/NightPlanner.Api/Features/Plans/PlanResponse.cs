using NightPlanner.Api.Features.Plans.BuildDraft;

namespace NightPlanner.Api.Features.Plans;

internal sealed record PlanResponse(
    Guid PlanId,
    int SiteId,
    DateOnly Night,
    string Status,
    string? Strategy,
    int? Version,
    DateTimeOffset? PublishedAt,
    decimal PlanValue,
    IReadOnlyList<PlanAssignmentResponse> Assignments,
    UnscheduledResponse Unscheduled,
    long? ElapsedMs,
    OrderOptimizationResponse? Optimization
);