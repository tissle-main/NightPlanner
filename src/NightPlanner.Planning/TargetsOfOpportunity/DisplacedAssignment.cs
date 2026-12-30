namespace NightPlanner.Planning.TargetsOfOpportunity;

/// <summary>Assignment that gave way to a target of opportunity.</summary>
/// <param name="Previous">Place it had.</param>
/// <param name="Value">Its value.</param>
/// <param name="Overlaps">Whether it was in the way itself and not only depended on such a block.</param>
/// <param name="Replacement">New place in the same plan; null when none was found.</param>
public sealed record DisplacedAssignment(DraftAssignment Previous, decimal Value, bool Overlaps, DraftAssignment? Replacement);