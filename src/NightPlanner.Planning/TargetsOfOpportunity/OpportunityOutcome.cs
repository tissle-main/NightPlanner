namespace NightPlanner.Planning.TargetsOfOpportunity;

public sealed record OpportunityOutcome(OpportunityPlacement? Placement, IReadOnlyList<TelescopeRejection> Rejections);