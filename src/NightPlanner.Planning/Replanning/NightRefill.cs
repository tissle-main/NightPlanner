namespace NightPlanner.Planning.Replanning;

public sealed record NightRefill(IReadOnlyList<DraftAssignment> Added, decimal PlanValueAfter);