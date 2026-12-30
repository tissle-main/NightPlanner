namespace NightPlanner.Planning.TargetsOfOpportunity;

/// <summary>Place found for a target of opportunity and its consequences.</summary>
/// <param name="NightDate">Date of the night.</param>
/// <param name="Assignment">New assignment.</param>
/// <param name="DisplacedValue">Total value of the displaced blocks.</param>
/// <param name="Displaced">Displaced assignments with their new places.</param>
public sealed record OpportunityPlacement(
    DateOnly NightDate,
    DraftAssignment Assignment,
    decimal DisplacedValue,
    IReadOnlyList<DisplacedAssignment> Displaced
);