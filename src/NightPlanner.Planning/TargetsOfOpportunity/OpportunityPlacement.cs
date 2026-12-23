namespace NightPlanner.Planning.TargetsOfOpportunity;

public sealed record OpportunityPlacement(
    DateOnly NightDate,
    DraftAssignment Assignment,
    decimal DisplacedValue,
    IReadOnlyList<DisplacedAssignment> Displaced
);