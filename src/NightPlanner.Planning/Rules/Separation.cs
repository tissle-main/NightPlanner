namespace NightPlanner.Planning.Rules;

/// <summary>Starts that another assignment makes impossible.</summary>
/// <param name="Other">Assignment that is in the way.</param>
/// <param name="Forbidden">Starts that are too close to it.</param>
internal sealed record Separation(PlannedAssignment Other, StartRange Forbidden);