namespace NightPlanner.Api.Features.Availability;

internal sealed record FreeIntervalResponse(int SiteId, int TelescopeId, int InstrumentId, DateTimeOffset Start, DateTimeOffset End);