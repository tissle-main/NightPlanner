namespace NightPlanner.Api.Features.Plans.Replan;

/// <summary>Result of replanning one night in a response.</summary>
/// <param name="Night">Date of the night.</param>
/// <param name="PlanId">Identifier of the plan.</param>
/// <param name="PlanValueBefore">Value of the plan before the change.</param>
/// <param name="PlanValueAfter">Value of the plan after the change.</param>
/// <param name="Unchanged">Number of assignments that stayed in place.</param>
/// <param name="Removed">Removed assignments.</param>
/// <param name="Added">Added assignments.</param>
internal sealed record ReplannedNightResponse(
    DateOnly Night,
    Guid PlanId,
    decimal PlanValueBefore,
    decimal PlanValueAfter,
    int Unchanged,
    IReadOnlyList<RemovedAssignmentResponse> Removed,
    IReadOnlyList<AddedAssignmentResponse> Added
);