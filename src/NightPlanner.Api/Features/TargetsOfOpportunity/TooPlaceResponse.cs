namespace NightPlanner.Api.Features.TargetsOfOpportunity;

/// <summary>Place in a plan.</summary>
/// <param name="TelescopeId">Telescope of the place.</param>
/// <param name="InstrumentId">Instrument of the place.</param>
/// <param name="Start">Start, UTC.</param>
/// <param name="End">End, UTC, exclusive.</param>
internal sealed record TooPlaceResponse(int TelescopeId, int InstrumentId, DateTimeOffset Start, DateTimeOffset End);