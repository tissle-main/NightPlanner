namespace NightPlanner.Planning.Rules;

internal sealed record Separation(PlannedAssignment Other, StartRange Forbidden);