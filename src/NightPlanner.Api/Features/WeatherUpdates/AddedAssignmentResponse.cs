namespace NightPlanner.Api.Features.WeatherUpdates;

internal sealed record AddedAssignmentResponse(int ObId, int TelescopeId, int InstrumentId, DateTimeOffset Start, DateTimeOffset End);