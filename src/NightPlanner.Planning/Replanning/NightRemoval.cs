namespace NightPlanner.Planning.Replanning;

/// <summary>Result of removing assignments that became impossible.</summary>
/// <param name="Removed">Removed assignments with the reasons.</param>
/// <param name="PlanValueBefore">Value of the plan before the removal.</param>
public sealed record NightRemoval(IReadOnlyList<RemovedAssignment> Removed, decimal PlanValueBefore);