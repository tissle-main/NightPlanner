namespace NightPlanner.Api.Features.TargetsOfOpportunity;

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