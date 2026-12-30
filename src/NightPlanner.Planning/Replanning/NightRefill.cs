namespace NightPlanner.Planning.Replanning;

/// <summary>Result of filling the free time of a published plan.</summary>
/// <param name="Added">New assignments.</param>
/// <param name="PlanValueAfter">Value of the plan with them.</param>
public sealed record NightRefill(IReadOnlyList<DraftAssignment> Added, decimal PlanValueAfter);