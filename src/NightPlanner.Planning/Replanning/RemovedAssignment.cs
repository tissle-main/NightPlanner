namespace NightPlanner.Planning.Replanning;

/// <summary>Assignment removed from a plan.</summary>
/// <param name="Assignment">Removed assignment.</param>
/// <param name="Rule">Code of the rule that it broke.</param>
public sealed record RemovedAssignment(DraftAssignment Assignment, string Rule);