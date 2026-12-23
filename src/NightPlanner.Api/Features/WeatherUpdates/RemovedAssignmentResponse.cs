namespace NightPlanner.Api.Features.WeatherUpdates;

internal sealed record RemovedAssignmentResponse(int ObId, int TelescopeId, int InstrumentId, DateTimeOffset Start, DateTimeOffset End, string Rule);