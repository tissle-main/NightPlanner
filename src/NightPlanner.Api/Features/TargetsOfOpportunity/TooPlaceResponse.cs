namespace NightPlanner.Api.Features.TargetsOfOpportunity;

internal sealed record TooPlaceResponse(int TelescopeId, int InstrumentId, DateTimeOffset Start, DateTimeOffset End);