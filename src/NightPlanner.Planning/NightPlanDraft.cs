namespace NightPlanner.Planning;

public sealed record NightPlanDraft(
    IReadOnlyList<DraftAssignment> Assignments,
    IReadOnlyList<UnscheduledBlock> Unscheduled,
    decimal PlanValue,
    OrderOptimization? Optimization
);