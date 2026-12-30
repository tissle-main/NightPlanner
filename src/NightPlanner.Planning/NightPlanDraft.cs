namespace NightPlanner.Planning;

/// <summary>Result of planning one night.</summary>
/// <param name="Assignments">Assignments of the draft.</param>
/// <param name="Unscheduled">Blocks that did not get a place.</param>
/// <param name="PlanValue">Value of the plan.</param>
/// <param name="Optimization">Effect of the order optimization; null when it was not requested.</param>
public sealed record NightPlanDraft(
    IReadOnlyList<DraftAssignment> Assignments,
    IReadOnlyList<UnscheduledBlock> Unscheduled,
    decimal PlanValue,
    OrderOptimization? Optimization
);