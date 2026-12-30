namespace NightPlanner.Planning.TargetsOfOpportunity;

/// <summary>Result of planning a target of opportunity.</summary>
/// <param name="Placement">Place that was found; null when there is none.</param>
/// <param name="Rejections">Telescopes that could not take the block, with the reasons.</param>
public sealed record OpportunityOutcome(OpportunityPlacement? Placement, IReadOnlyList<TelescopeRejection> Rejections);