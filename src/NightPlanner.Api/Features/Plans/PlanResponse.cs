using NightPlanner.Api.Features.Plans.BuildDraft;

namespace NightPlanner.Api.Features.Plans;

/// <summary>Plan in a response.</summary>
/// <param name="PlanId">Identifier of the plan.</param>
/// <param name="SiteId">Site of the plan.</param>
/// <param name="Night">Date of the night.</param>
/// <param name="Status">Current status.</param>
/// <param name="Strategy">Strategy that built the plan; null when it is unknown.</param>
/// <param name="Version">Number of the latest version; null for a draft.</param>
/// <param name="PublishedAt">Moment of publication; null for a draft.</param>
/// <param name="PlanValue">Value of the plan.</param>
/// <param name="Assignments">Assignments, ordered by time.</param>
/// <param name="Unscheduled">Blocks that did not get into the plan.</param>
/// <param name="ElapsedMs">Time of the calculation, in milliseconds; only for a draft that has just been built.</param>
/// <param name="Optimization">Effect of the order optimization; only for a draft that has just been built.</param>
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