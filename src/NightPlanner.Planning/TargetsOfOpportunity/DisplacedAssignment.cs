namespace NightPlanner.Planning.TargetsOfOpportunity;

public sealed record DisplacedAssignment(DraftAssignment Previous, decimal Value, bool Overlaps, DraftAssignment? Replacement);