namespace NightPlanner.Planning.Replanning;

public sealed record NightRemoval(IReadOnlyList<RemovedAssignment> Removed, decimal PlanValueBefore);