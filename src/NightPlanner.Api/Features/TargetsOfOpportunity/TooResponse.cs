namespace NightPlanner.Api.Features.TargetsOfOpportunity;

/// <summary>Placed target of opportunity.</summary>
/// <param name="ObId">Created observation block.</param>
/// <param name="PlanId">Plan that contains it.</param>
/// <param name="SiteId">Site of the plan.</param>
/// <param name="Night">Date of the night.</param>
/// <param name="TelescopeId">Telescope of the assignment.</param>
/// <param name="InstrumentId">Instrument of the assignment.</param>
/// <param name="Start">Start, UTC.</param>
/// <param name="End">End, UTC, exclusive.</param>
/// <param name="DisplacedValue">Total value of the displaced blocks.</param>
/// <param name="Displaced">Displaced blocks with their new places.</param>
internal sealed record TooResponse(
    int ObId,
    Guid PlanId,
    int SiteId,
    DateOnly Night,
    int TelescopeId,
    int InstrumentId,
    DateTimeOffset Start,
    DateTimeOffset End,
    decimal DisplacedValue,
    IReadOnlyList<DisplacedBlockResponse> Displaced
);